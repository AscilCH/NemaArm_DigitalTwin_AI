import os
import json
"""
evaluate_act_unity.py
Ce script charge un modèle ACT entraîné et l'exécute en direct dans le Digital Twin (Unity).
"""
import time
import sys
import torch
import argparse
import numpy as np

sys.path.insert(0, r'C:\Users\USER\Documents\dtwin\dtwin-unity-phy\lerobot_ws\lerobot\src')
sys.path.insert(0, r'C:\Users\USER\Documents\dtwin\dtwin-unity-phy\lerobot_ws\lerobot_robot_nema_arm')

from lerobot_robot_nema_arm.nema_arm import NemaArm
from lerobot_robot_nema_arm.config_nema_arm import NemaArmConfig

# HACK: Bypass draccus argparse bug on Python 3.14 which crashes on generic types
import draccus
import json
def mock_draccus_parse(cls, config_file, args=None):
    with open(config_file, "r") as f:
        cfg_data = json.load(f)
    return draccus.decode(cls, cfg_data)
draccus.parse = mock_draccus_parse

from lerobot.policies.act.modeling_act import ACTPolicy

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--policy", type=str, default=r"C:\Users\USER\Documents\dtwin\lerobot\outputs\train\2026-07-17\18-55-34_act\checkpoints\100000\pretrained_model", help="Dossier du modèle")
    args = parser.parse_args()

    print("========================================")
    print("      ACT INFERENCE IN UNITY")
    print("========================================")

    device = "cuda" if torch.cuda.is_available() else "cpu"
    print(f"Chargement du modèle ACT depuis {args.policy} sur {device}...")
    
    try:
        policy = ACTPolicy.from_pretrained(args.policy, device=device)
        # Activer l'exécution par chunks (open-loop) pour éviter les micro-tremblements
        policy.config.temporal_ensemble_coeff = None
        policy.config.n_action_steps = 50
        policy.eval()
            
    except Exception as e:
        print(f"\nERREUR: Impossible de charger le modèle. Exception: {e}")
        sys.exit(1)

    config = NemaArmConfig(use_camera=True, cam_type="unity", cam_width=640, cam_height=480)
    robot = NemaArm(config)
    
    print("Connexion à Unity en cours...")
    robot.connect()
    time.sleep(1.0)
    
    print("\n[AUTO] Placement initial à la position HOME...")
    home_joints = {
        "joint_basis_arm1.pos": 0.0,
        "joint_arm1_arm2.pos": 0.0,
        "joint_arm2_arm3.pos": 0.0,
        "joint_arm3_greifer.pos": 0.0,
        "joint_greifer_finger1.pos": 0.0,
        "joint_greifer_finger2.pos": 0.0,
        "joint_greifer_finger3.pos": 0.0
    }
    # Send home command directly and wait
    robot.send_action(home_joints)
    time.sleep(1.5)
    
    # Empty policy action queue
    if hasattr(policy, "reset"):
        policy.reset()

    print("\n🚀 L'IA A MAINTENANT LE CONTRÔLE DU ROBOT ! 🚀")
    
    TARGET_FPS = 15  # MUST match training dataset FPS (15 FPS, NOT 30!)

    stats_path = r"C:\Users\USER\.cache\huggingface\lerobot\nema_gamepad_extended\meta\stats.json"
    if not os.path.exists(stats_path):
        print(f"ATTENTION: {stats_path} introuvable ! Les actions ne seront pas normalisées.")
        dataset_stats = None
    else:
        print(f"[INFO] Chargement des stats de normalisation depuis {stats_path}")
        with open(stats_path, "r") as f:
            dataset_stats = json.load(f)
            
        def to_tensor(val):
            return torch.tensor(val, dtype=torch.float32, device=device)
            
        state_mean = to_tensor(dataset_stats["observation.state"]["mean"])
        state_std = to_tensor(dataset_stats["observation.state"]["std"])
        cam_top_mean = to_tensor(dataset_stats["observation.images.cam_top"]["mean"]).view(1, 3, 1, 1)
        cam_top_std = to_tensor(dataset_stats["observation.images.cam_top"]["std"]).view(1, 3, 1, 1)
        cam_side_mean = to_tensor(dataset_stats["observation.images.cam_side"]["mean"]).view(1, 3, 1, 1)
        cam_side_std = to_tensor(dataset_stats["observation.images.cam_side"]["std"]).view(1, 3, 1, 1)
        action_mean = to_tensor(dataset_stats["action"]["mean"])
        action_std = to_tensor(dataset_stats["action"]["std"])

    print("Début de la boucle d'inférence (Appuyez sur Ctrl+C pour arrêter)...")
    
    try:
        step_idx = 0

        while True:
            loop_start = time.perf_counter()
            step_idx += 1
            
            # 1. Lire l'observation (images + états des moteurs)
            obs = robot.get_observation()
            
            # 2. Formater pour PyTorch (batch_size=1)
            batch_obs = {}
            for k, v in obs.items():
                if "cam" in k:
                    # Conversion d'image pour PyTorch (C, H, W) normalisée [0, 1]
                    img = torch.from_numpy(v).float() / 255.0
                    img = img.permute(2, 0, 1).unsqueeze(0).to(device)
                    # Normalisation avec moyenne et écart type du dataset
                    if dataset_stats is not None:
                        if "cam_top" in k:
                            img = (img - cam_top_mean) / cam_top_std
                        elif "cam_side" in k:
                            img = (img - cam_side_mean) / cam_side_std
                    batch_obs[f"observation.images.{k}"] = img
            
            # Reconstruire le vecteur d'état complet
            state_keys = [k for k in robot.observation_features.keys() if "cam" not in k]
            state_array = [obs[k] for k in state_keys]
            state_tensor = torch.tensor([state_array], dtype=torch.float32).to(device)
            
            # Normalisation de l'état
            if dataset_stats is not None:
                state_tensor = (state_tensor - state_mean) / (state_std + 1e-8)
            batch_obs["observation.state"] = state_tensor
            
            # 3. Prédiction de l'action via la politique
            with torch.inference_mode():
                pred_action = policy.select_action(batch_obs)
                
                # IMPORTANT: la politique a été entraînée avec des actions normalisées
                if dataset_stats is not None:
                    # Dénormaliser l'action
                    pred_action = pred_action * action_std + action_mean

            # 4. Formater l'action et l'envoyer à Unity
            action_array = pred_action.squeeze(0).cpu().numpy()
            
            action_dict = {}
            action_keys = list(robot.action_features.keys())
            for i, k in enumerate(action_keys):
                action_dict[k] = float(action_array[i])
                
            # --- DEBUG PRINTS ---
            if getattr(robot, "_debug_step", 0) % 15 == 0:
                print(f"\n[DEBUG] Step {step_idx} — PREDICTED ACTIONS (Radians):")
                for k, v in action_dict.items():
                    print(f"  {k}: {v:.4f}")
                
                # Check camera images and save to video!
                for k, v in obs.items():
                    if "cam" in k and v is not None:
                        img_sum = v.sum()
                        print(f"  [CAMERA DEBUG] {k}: sum={img_sum}")
                        
                        # SAVE VIDEO TO DISK FOR DEBUGGING
                        if not hasattr(robot, "_vid_writers"):
                            robot._vid_writers = {}
                            
                        if k not in robot._vid_writers:
                            import cv2
                            fourcc = cv2.VideoWriter_fourcc(*'mp4v')
                            h, w, _ = v.shape
                            robot._vid_writers[k] = cv2.VideoWriter(f"debug_{k}.mp4", fourcc, TARGET_FPS, (w, h))
                            
                        robot._vid_writers[k].write(cv2.cvtColor(v, cv2.COLOR_RGB2BGR))
                        
            robot._debug_step = getattr(robot, "_debug_step", 0) + 1
            # --------------------

            robot.send_action(action_dict)
            
            # Respecter les 15 FPS (même vitesse que l'entraînement !)
            elapsed = time.perf_counter() - loop_start
            if elapsed < (1.0/TARGET_FPS):
                time.sleep((1.0/TARGET_FPS) - elapsed)
                
    except KeyboardInterrupt:
        print("\nArrêt manuel de l'IA.")
    except Exception as e:
        print(f"ERREUR: {e}")
    finally:
        robot.disconnect()

if __name__ == "__main__":
    main()
