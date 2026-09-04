import os
import json
"""
evaluate_act_unity.py
Ce script charge un modèle ACT entraîné et l'exécute en direct dans le Digital Twin (Unity).
"""
import time
import sys
import socket
import torch
import argparse
import numpy as np

sys.path.insert(0, r'C:\Users\USER\Documents\Projects\dtwin\lerobot\src')
sys.path.insert(0, r'C:\Users\USER\Documents\Projects\dtwin\NemaArm_DigitalTwin_AI\Python')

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
    parser.add_argument("--policy", type=str, default=r"C:\Users\USER\Documents\Projects\dtwin\lerobot\outputs\train\2026-07-17\18-55-34_act\checkpoints\100000\pretrained_model", help="Dossier du modèle")
    args = parser.parse_args()

    print("========================================")
    print("      ACT INFERENCE IN UNITY")
    print("========================================")

    device = "cuda" if torch.cuda.is_available() else "cpu"
    print(f"Chargement du modèle ACT depuis {args.policy} sur {device}...")
    
    try:
        policy = ACTPolicy.from_pretrained(args.policy, device=device)
        # Garder les paramètres originaux du modèle (chunk_size=100, n_action_steps=100)
        # NE PAS changer n_action_steps — le modèle a été entraîné avec 100 pas par chunk
        policy.config.temporal_ensemble_coeff = None
        policy.eval()
        print(f"[INFO] chunk_size={policy.config.chunk_size}, n_action_steps={policy.config.n_action_steps}")
            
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

    print("\n[START] L'IA A MAINTENANT LE CONTROLE DU ROBOT ! [START]")
    
    TARGET_FPS = 15  # MUST match training dataset FPS (15 FPS, NOT 30!)

    # Load normalization stats directly from the model's safetensors files
    # These are embedded IN the checkpoint — no need for external stats.json!
    model_path = args.policy
    pre_path = os.path.join(model_path, "policy_preprocessor_step_3_normalizer_processor.safetensors")
    post_path = os.path.join(model_path, "policy_postprocessor_step_0_unnormalizer_processor.safetensors")

    def to_dev(t): return torch.tensor(t, dtype=torch.float32).to(device)

    if os.path.exists(pre_path) and os.path.exists(post_path):
        print(f"[INFO] Chargement des stats de normalisation depuis le checkpoint local...")
        from safetensors.torch import load_file as load_safetensors
        pre_stats = load_safetensors(pre_path)
        post_stats = load_safetensors(post_path)

        state_mean    = pre_stats["observation.state.mean"].to(device)
        state_std     = pre_stats["observation.state.std"].to(device)
        cam_top_mean  = pre_stats["observation.images.cam_top.mean"].to(device).view(1, 3, 1, 1)
        cam_top_std   = pre_stats["observation.images.cam_top.std"].to(device).view(1, 3, 1, 1)
        cam_side_mean = pre_stats["observation.images.cam_side.mean"].to(device).view(1, 3, 1, 1)
        cam_side_std  = pre_stats["observation.images.cam_side.std"].to(device).view(1, 3, 1, 1)
        action_mean   = post_stats["action.mean"].to(device)
        action_std    = post_stats["action.std"].to(device)
        dataset_stats = True
        print(f"[INFO] Stats chargées ! action_mean={action_mean.tolist()}")
    else:
        # FALLBACK: stats extraites directement du checkpoint InfectV22/nema_act_model_extended
        # Ces valeurs sont identiques pour le modèle local et HuggingFace (même checkpoint)
        print(f"[INFO] Safetensors non trouvés dans '{model_path}' — utilisation des stats embarquées.")
        state_mean    = to_dev([-0.024043, -1.004624, -0.707137, -0.755615, 0.280471, 0.280471, 0.280471])
        state_std     = to_dev([ 0.777212,  0.443013,  0.540900,  0.440978, 0.343024, 0.343024, 0.343024])
        cam_top_mean  = to_dev([0.485, 0.456, 0.406]).view(1, 3, 1, 1)
        cam_top_std   = to_dev([0.229, 0.224, 0.225]).view(1, 3, 1, 1)
        cam_side_mean = to_dev([0.485, 0.456, 0.406]).view(1, 3, 1, 1)
        cam_side_std  = to_dev([0.229, 0.224, 0.225]).view(1, 3, 1, 1)
        action_mean   = to_dev([-0.021647, -1.007122, -0.710647, -0.758310, 0.280471, 0.280471, 0.280471])
        action_std    = to_dev([ 0.778564,  0.439939,  0.540488,  0.439663, 0.343024, 0.343024, 0.343024])
        dataset_stats = True
        print(f"[INFO] Stats embarquées utilisées. action_mean={action_mean.tolist()}")

    # ── UDP telemetry for live dashboard ──
    DASHBOARD_PORT = 9876
    telem_sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    telem_addr = ("127.0.0.1", DASHBOARD_PORT)
    def send_telemetry(payload):
        try:
            telem_sock.sendto(json.dumps(payload).encode("utf-8"), telem_addr)
        except Exception:
            pass  # Dashboard not running — silently ignore
    print(f"[INFO] Telemetry UDP → 127.0.0.1:{DASHBOARD_PORT}")

    print("Début de la boucle d'inférence (Appuyez sur Ctrl+C pour arrêter)...")
    
    try:
        step_idx = 0
        chunk_pos = 0  # track position within the current action chunk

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
            infer_start = time.perf_counter()
            
            # Track chunk position: detect when policy generates a new chunk
            queue_was_empty = len(policy._action_queue) == 0
            
            with torch.inference_mode():
                pred_action = policy.select_action(batch_obs)
                
                # IMPORTANT: la politique a été entraînée avec des actions normalisées
                if dataset_stats is not None:
                    # Dénormaliser l'action
                    pred_action = pred_action * action_std + action_mean
            
            infer_ms = (time.perf_counter() - infer_start) * 1000
            
            # Track chunk position
            if queue_was_empty:
                chunk_pos = 1
                # Send the full predicted chunk to the dashboard
                try:
                    # The queue was just filled — reconstruct the chunk from queue + current action
                    chunk_actions = [pred_action.squeeze(0).cpu().numpy().tolist()]
                    for a in policy._action_queue:
                        denorm_a = a * action_std + action_mean if dataset_stats else a
                        chunk_actions.append(denorm_a.squeeze(0).cpu().numpy().tolist())
                    send_telemetry({"type": "chunk", "actions": chunk_actions})
                except Exception:
                    pass
            else:
                chunk_pos += 1

            # 4. Formater l'action et l'envoyer à Unity
            action_array = pred_action.squeeze(0).cpu().numpy()
            
            action_dict = {}
            action_keys = list(robot.action_features.keys())
            for i, k in enumerate(action_keys):
                action_dict[k] = float(action_array[i])
                
            # ── Send telemetry to dashboard ──
            send_telemetry({
                "type": "step",
                "step": step_idx,
                "predicted": list(action_array.tolist()),
                "actual": state_array,
                "latency_ms": round(infer_ms, 2),
                "chunk_pos": chunk_pos,
                "chunk_size": policy.config.n_action_steps,
                "device": device,
            })
            
            # Send camera frames at ~5 fps (every 3rd step at 15 fps)
            if step_idx % 3 == 1:
                import cv2
                import base64
                for k, v in obs.items():
                    if "cam" in k and v is not None:
                        small = cv2.resize(v, (160, 120))
                        _, jpeg = cv2.imencode('.jpg', cv2.cvtColor(small, cv2.COLOR_RGB2BGR), [cv2.IMWRITE_JPEG_QUALITY, 60])
                        b64 = base64.b64encode(jpeg.tobytes()).decode('ascii')
                        send_telemetry({"type": "camera", "name": k, "jpeg_b64": b64, "h": 120, "w": 160})
            
            # --- DEBUG PRINTS ---
            if step_idx % 15 == 1:
                print(f"\n[DEBUG] Step {step_idx} — PREDICTED ACTIONS (Radians):")
                for k, v in action_dict.items():
                    print(f"  {k}: {v:.4f}")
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


