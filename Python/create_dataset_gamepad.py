import time
import sys
import msvcrt
import argparse
import os
import math

os.environ['PYGAME_HIDE_SUPPORT_PROMPT'] = "hide"
import pygame

print("[INFO] Chargement des bibliotheques... (patientez 10-20 sec)")
try:
    from lerobot_robot_nema_arm.nema_arm import NemaArm, NemaArmConfig
    from lerobot.datasets.lerobot_dataset import LeRobotDataset
    from lerobot.utils.feature_utils import build_dataset_frame, hw_to_dataset_features
except Exception as e:
    print(f"ERREUR FATALE: {e}")
    sys.exit(1)

def execute_trajectory(robot, start_joints, end_joints, target_gripper, dataset, dataset_features, args, steps, is_recording):
    current = dict(start_joints)
    frame_period = 1.0 / args.fps
    
    for i in range(1, steps + 1):
        loop_start = time.perf_counter()
        
        action = {}
        for k in ["joint_basis_arm1.pos", "joint_arm1_arm2.pos", "joint_arm2_arm3.pos", "joint_arm3_greifer.pos"]:
            current[k] = start_joints[k] + (end_joints[k] - start_joints[k]) * (i / steps)
            action[k] = current[k]
            
        action["joint_greifer_finger1.pos"] = target_gripper
        action["joint_greifer_finger2.pos"] = target_gripper
        action["joint_greifer_finger3.pos"] = target_gripper
        
        robot.send_action(action)
        obs = robot.get_observation()
        
        if is_recording and dataset is not None:
            obs_frame = build_dataset_frame(dataset_features, obs, prefix="observation")
            action_frame = build_dataset_frame(dataset_features, action, prefix="action")
            frame = {**obs_frame, **action_frame, "task": args.task}
            dataset.add_frame(frame)
            
        elapsed = time.perf_counter() - loop_start
        if elapsed < frame_period:
            time.sleep(frame_period - elapsed)
            
    return current

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--repo_id", default=f"mon_dataset_gamepad_{int(time.time())}", help="Nom du dataset")
    parser.add_argument("--fps", type=int, default=15)
    parser.add_argument("--task", default="Pick and place the cube")
    args = parser.parse_args()

    print("========================================")
    print("    RECORDING DATASET - GAMEPAD")
    print("========================================")
    
    pygame.init()
    pygame.joystick.init()
    joystick = None
    if pygame.joystick.get_count() > 0:
        joystick = pygame.joystick.Joystick(0)
        try:
            joystick.init()
        except Exception:
            pass
        print(f"[MANETTE] Connectee: {joystick.get_name()}")
    else:
        print("[ERREUR] Aucune manette connectee ! Branche la manette et relance le script.")

    config = NemaArmConfig(use_camera=True, cam_type="unity")
    robot = NemaArm(config)
    
    print("\n[ATTENTION] Clique sur Play dans Unity MAINTENANT !!!")
    robot.connect()
    print("=> CONNECTE A UNITY !")
    time.sleep(1.0)

    home_joints = {
        "joint_basis_arm1.pos": 0.0,
        "joint_arm1_arm2.pos": 0.0,
        "joint_arm2_arm3.pos": 0.0,
        "joint_arm3_greifer.pos": 0.0
    }
    
    print("[AUTO] Placement initial a la position HOME...")
    joints = execute_trajectory(robot, home_joints, home_joints, 0.0, None, None, args, steps=10, is_recording=False)
    
    dataset_features = {}
    action_features = hw_to_dataset_features(robot.action_features, "action", True)
    obs_features = hw_to_dataset_features(robot.observation_features, "observation", True)
    dataset_features = {**action_features, **obs_features}

    dataset = LeRobotDataset.create(
        repo_id=args.repo_id,
        fps=args.fps,
        features=dataset_features,
        robot_type=robot.name,
        use_videos=True
    )

    print("\n--- COMMANDES ---")
    print("O (Clavier) / Bouton START (Manette 9/10) : START Episode")
    print("P (Clavier) / Bouton SELECT (Manette 8)   : STOP & SAVE Episode")
    print("M (Clavier) / Bouton B (Manette 1/2)      : DISCARD Episode")
    print("Joysticks : Piloter le bras doucement !")
    print("Bouton A (Bouton 0/1) : Ouvrir / Fermer pince")
    print("Ctrl+C : QUITTER")
    print("-----------------\n")

    joints = home_joints.copy()
    
    gripper_open = True
    grip_strength_max = 0.7
    gripper_pos = 0.0
    
    max_speed = 0.06  # Vitesse max par frame
    deadzone = 0.15
    
    recording = False
    episode_count = 0
    frame_period = 1.0 / args.fps

    running = True
    
    prev_btn_a = False
    prev_btn_start = False
    prev_btn_select = False
    prev_btn_b = False
    prev_btn_reset = False

    try:
        while running:
            loop_start = time.perf_counter()
            pygame.event.pump()
            
            # --- 1. CLAVIER (Secours) ---
            while msvcrt.kbhit():
                key = msvcrt.getch()
                if key in (b'\xe0', b'\x00'):
                    msvcrt.getch()
                    continue
                if key == b'\x03' or key == b'\x1b':
                    running = False
                    break
                
                try: char = key.decode('utf-8').lower()
                except: char = ""

                if char == 'o':
                    if not recording:
                        print("[AUTO] Placement en position HOME avant de filmer...")
                        joints = execute_trajectory(robot, joints, home_joints, 0.0, dataset, dataset_features, args, steps=20, is_recording=False)
                        gripper_open = True; gripper_pos = 0.0
                        recording = True
                        print(f"[\u25CF REC] Episode {episode_count} demarre ! Pilote a la manette.")
                elif char == 'p':
                    if recording:
                        dataset.save_episode()
                        print(f"[SAVE] Episode {episode_count} sauvegarde !")
                        episode_count += 1
                        recording = False
                    print("[AUTO] Retour a HOME...")
                    joints = execute_trajectory(robot, joints, home_joints, 0.0, dataset, dataset_features, args, steps=20, is_recording=False)
                    gripper_open = True; gripper_pos = 0.0
                elif char == 'm':
                    if recording:
                        try: dataset.clear_episode_buffer()
                        except: pass
                        print(f"[DISCARD] Episode {episode_count} annule.")
                        recording = False
                    print("[AUTO] Retour a HOME...")
                    joints = execute_trajectory(robot, joints, home_joints, 0.0, dataset, dataset_features, args, steps=20, is_recording=False)
                    gripper_open = True; gripper_pos = 0.0

            # --- 2. MANETTE ---
            if joystick is not None:
                # Charger le mapping s'il existe
                import json
                mapping = {}
                if os.path.exists("gamepad_mapping.json"):
                    with open("gamepad_mapping.json", "r") as f:
                        mapping = json.load(f)
                
                axis_l_x_id = mapping.get("AXIS_LEFT_X", 0)
                axis_l_y_id = mapping.get("AXIS_LEFT_Y", 1)
                axis_r_x_id = mapping.get("AXIS_RIGHT_X", 3)
                axis_r_y_id = mapping.get("AXIS_RIGHT_Y", 2)
                
                num_axes = joystick.get_numaxes()
                ax_l_x = joystick.get_axis(axis_l_x_id) if num_axes > axis_l_x_id else 0
                ax_l_y = joystick.get_axis(axis_l_y_id) if num_axes > axis_l_y_id else 0
                ax_r_x = joystick.get_axis(axis_r_x_id) if num_axes > axis_r_x_id else 0
                ax_r_y = joystick.get_axis(axis_r_y_id) if num_axes > axis_r_y_id else 0

                if abs(ax_l_x) > deadzone: joints["joint_basis_arm1.pos"] += max_speed * ax_l_x
                if abs(ax_l_y) > deadzone: joints["joint_arm1_arm2.pos"] -= max_speed * ax_l_y
                if abs(ax_r_y) > deadzone: joints["joint_arm2_arm3.pos"] -= max_speed * ax_r_y
                if abs(ax_r_x) > deadzone: joints["joint_arm3_greifer.pos"] += max_speed * ax_r_x

                num_btns = joystick.get_numbuttons()
                
                # Boutons mappes
                btn_a_idx = mapping.get("BTN_PINCE", 2 if num_btns == 12 else 0)
                if joystick.get_button(btn_a_idx) and not prev_btn_a:
                    gripper_open = not gripper_open
                    print(f"[PINCE] {'Ouverte' if gripper_open else 'Fermee'}")
                prev_btn_a = joystick.get_button(btn_a_idx)

                btn_start_idx = mapping.get("BTN_START", 9 if num_btns >= 10 else 7)
                if joystick.get_button(btn_start_idx) and not prev_btn_start:
                    if not recording:
                        print("[AUTO] Placement en position HOME avant de filmer...")
                        joints = execute_trajectory(robot, joints, home_joints, 0.0, dataset, dataset_features, args, steps=20, is_recording=False)
                        gripper_open = True; gripper_pos = 0.0
                        recording = True
                        print(f"[\u25CF REC] Episode {episode_count} demarre !")
                prev_btn_start = joystick.get_button(btn_start_idx)

                btn_select_idx = mapping.get("BTN_SAVE", 8 if num_btns >= 9 else 6)
                if joystick.get_button(btn_select_idx) and not prev_btn_select:
                    if recording:
                        dataset.save_episode()
                        print(f"[SAVE] Episode {episode_count} sauvegarde !")
                        episode_count += 1
                        recording = False
                    print("[AUTO] Retour a HOME...")
                    joints = execute_trajectory(robot, joints, home_joints, 0.0, dataset, dataset_features, args, steps=20, is_recording=False)
                    gripper_open = True; gripper_pos = 0.0
                prev_btn_select = joystick.get_button(btn_select_idx)
                
                btn_b_idx = mapping.get("BTN_DISCARD", 1)
                if joystick.get_button(btn_b_idx) and not prev_btn_b:
                    if recording:
                        try: dataset.clear_episode_buffer()
                        except: pass
                        print(f"[DISCARD] Episode {episode_count} annule.")
                        recording = False
                    print("[AUTO] Retour a HOME...")
                    joints = execute_trajectory(robot, joints, home_joints, 0.0, dataset, dataset_features, args, steps=20, is_recording=False)
                    gripper_open = True; gripper_pos = 0.0
                prev_btn_b = joystick.get_button(btn_b_idx)
                
                # RESET Manuel
                btn_reset_idx = mapping.get("BTN_RESET", 3)
                if joystick.get_button(btn_reset_idx) and not prev_btn_reset:
                    if recording:
                        try: dataset.clear_episode_buffer()
                        except: pass
                        print(f"[RESET] Enregistrement en cours annule.")
                        recording = False
                    print("[MANUAL RESET] Retour a la position HOME...")
                    joints = execute_trajectory(robot, joints, home_joints, 0.0, dataset, dataset_features, args, steps=20, is_recording=False)
                    gripper_open = True; gripper_pos = 0.0
                prev_btn_reset = joystick.get_button(btn_reset_idx)

            gripper_pos = 0.0 if gripper_open else grip_strength_max
            
            action = {
                "joint_basis_arm1.pos": joints["joint_basis_arm1.pos"],
                "joint_arm1_arm2.pos": joints["joint_arm1_arm2.pos"],
                "joint_arm2_arm3.pos": joints["joint_arm2_arm3.pos"],
                "joint_arm3_greifer.pos": joints["joint_arm3_greifer.pos"],
                "joint_greifer_finger1.pos": gripper_pos,
                "joint_greifer_finger2.pos": gripper_pos,
                "joint_greifer_finger3.pos": gripper_pos
            }
            
            robot.send_action(action)
            obs = robot.get_observation()
            
            if recording:
                obs_frame = build_dataset_frame(dataset_features, obs, prefix="observation")
                action_frame = build_dataset_frame(dataset_features, action, prefix="action")
                frame = {**obs_frame, **action_frame, "task": args.task}
                dataset.add_frame(frame)
            
            elapsed = time.perf_counter() - loop_start
            if elapsed < frame_period:
                time.sleep(frame_period - elapsed)

    except KeyboardInterrupt:
        pass
    finally:
        pygame.quit()
        robot.disconnect()
        print(f"\n[FIN] {episode_count} episodes enregistres !")

if __name__ == "__main__":
    main()
