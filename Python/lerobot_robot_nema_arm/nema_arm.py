"""
nema_arm.py — LeRobot Robot Klasse für den 4-DOF NEMA Stepper Arm.

Geändert für Windows Software-in-the-Loop Simulation:
Nutzt direkten WebSocket Server um mit Unity zu kommunizieren.
"""

import threading
import time
from typing import Any

import base64
import cv2
import numpy as np
from lerobot.robots import Robot

from .config_nema_arm import NemaArmConfig
from .recamera import ReCamera, ReCameraConfig
from .ws_server import UnityWSServer


class NemaArm(Robot):
    config_class = NemaArmConfig
    name = "nema_arm"

    def __init__(self, config: NemaArmConfig):
        super().__init__(config)
        self.config = config

        self._ws_server = None
        self._received_first_js = False

        # Kamera initialisieren (nur wenn use_camera=True)
        self.cameras = {}
        if config.use_camera:
            if config.cam_type != "unity":
                self.cameras["cam_top"] = ReCamera(ReCameraConfig(
                    camera_type=config.cam_type,
                    usb_device=config.cam_usb_device,
                    usb_index=config.cam_usb_index,
                    rtsp_url=config.cam_rtsp_url,
                    width=config.cam_width,
                    height=config.cam_height,
                    fps=config.cam_fps,
                ))
            else:
                self._unity_cam_cache = {
                    "cam_top": np.zeros((config.cam_height, config.cam_width, 3), dtype=np.uint8),
                    "cam_side": np.zeros((config.cam_height, config.cam_width, 3), dtype=np.uint8)
                }

    @property
    def observation_features(self) -> dict:
        features = {}
        for j in self.config.arm_joints:
            features[f"{j}.pos"] = float
        for j in self.config.finger_joints:
            features[f"{j}.pos"] = float
        if self.config.use_camera:
            features["cam_top"] = (self.config.cam_height, self.config.cam_width, 3)
            if self.config.cam_type == "unity":
                features["cam_side"] = (self.config.cam_height, self.config.cam_width, 3)
        return features

    @property
    def action_features(self) -> dict:
        features = {f"{j}.pos": float for j in self.config.arm_joints}
        for j in self.config.finger_joints:
            features[f"{j}.pos"] = float
        return features

    @property
    def is_connected(self) -> bool:
        if self._ws_server is None:
            return False
        # We consider it connected if we received at least one joint_states message
        return self._ws_server.get_latest_message(self.config.joint_states_topic) is not None

    def connect(self, calibrate: bool = True) -> None:
        """
        Startet den WebSocket Server und wartet auf Unity /joint_states.
        """
        self._ws_server = UnityWSServer()

        print(f"[NemaArm] Warte auf '{self.config.joint_states_topic}' via WebSocket (Port 9091)...")
        deadline = time.time() + self.config.connection_timeout_s
        
        while time.time() < deadline:
            msg = self._ws_server.get_latest_message(self.config.joint_states_topic)
            if msg is not None:
                self._received_first_js = True
                break
            time.sleep(0.05)
            
        if not self._received_first_js:
            raise TimeoutError(
                f"[NemaArm] Keine Nachrichten auf '{self.config.joint_states_topic}' "
                f"nach {self.config.connection_timeout_s}s.\n"
                "Ist Unity im Play Mode?"
            )

        print(f"[NemaArm] Verbunden. "
              f"{len(self.config.arm_joints)} Arm-Joints + "
              f"{len(self.config.finger_joints)} Finger-Joints.")

        # Kamera verbinden
        for cam_name, cam in self.cameras.items():
            cam.connect()
            print(f"[NemaArm] Kamera '{cam_name}' verbunden.")

    def disconnect(self) -> None:
        for cam_name, cam in self.cameras.items():
            cam.disconnect()

        if self._ws_server:
            # We don't necessarily shutdown the server here because Teleop might be using it,
            # but we clear our reference. The singleton lives on.
            self._ws_server = None

        self._received_first_js = False
        print("[NemaArm] Getrennt.")

    @property
    def is_calibrated(self) -> bool:
        return True

    def calibrate(self) -> None:
        pass

    def configure(self) -> None:
        pass

    def get_observation(self) -> dict[str, Any]:
        """
        Liest aktuelle Gelenkpositionen via WebSocket von Unity.
        """
        if not self.is_connected:
            raise ConnectionError("[NemaArm] Nicht verbunden. connect() aufrufen.")

        msg = self._ws_server.get_latest_message(self.config.joint_states_topic)
        js = msg.get("msg", {}) if msg else {}
        names = js.get("name", [])
        positions = js.get("position", [])

        obs = {}
        all_joints = self.config.arm_joints + self.config.finger_joints
        for joint_name in all_joints:
            if joint_name in names:
                idx = names.index(joint_name)
                obs[f"{joint_name}.pos"] = float(positions[idx])
            else:
                obs[f"{joint_name}.pos"] = 0.0
                
        # Extraire les coordonnées dynamiques du cube si elles sont envoyées par Unity
        if "cube_r" in names:
            obs["cube_r"] = float(positions[names.index("cube_r")])
        if "cube_angle" in names:
            obs["cube_angle"] = float(positions[names.index("cube_angle")])
        if "cube_h" in names:
            obs["cube_h"] = float(positions[names.index("cube_h")])
        if "is_gripping" in names:
            obs["is_gripping"] = float(positions[names.index("is_gripping")])

        for cam_name, cam in self.cameras.items():
            obs[cam_name] = cam.async_read()

        if self.config.use_camera and self.config.cam_type == "unity":
            if not hasattr(self, "_last_cam_msg_id"):
                self._last_cam_msg_id = {}

            for cam_key, topic in [("cam_top", self.config.cam_top_topic), ("cam_side", self.config.cam_side_topic)]:
                cam_msg = self._ws_server.get_latest_message(topic)
                if cam_msg and "msg" in cam_msg and "data" in cam_msg["msg"]:
                    msg_id = id(cam_msg)
                    if self._last_cam_msg_id.get(cam_key) != msg_id:
                        try:
                            b64_data = cam_msg["msg"]["data"]
                            img_bytes = base64.b64decode(b64_data)
                            np_arr = np.frombuffer(img_bytes, np.uint8)
                            img = cv2.imdecode(np_arr, cv2.IMREAD_COLOR)
                            if img is not None:
                                img = cv2.cvtColor(img, cv2.COLOR_BGR2RGB)
                                self._unity_cam_cache[cam_key] = img
                                self._last_cam_msg_id[cam_key] = msg_id
                        except Exception as e:
                            pass
                obs[cam_key] = self._unity_cam_cache.get(cam_key)

        return obs

    def send_action(self, action: dict[str, Any]) -> dict[str, Any]:
        """
        Sendet Ziel-Gelenkpositionen via WebSocket an Unity.
        """
        if self._ws_server is None:
            raise ConnectionError("[NemaArm] Nicht verbunden.")

        # Construire le message au format attendu par Unity (type JointState ou array direct)
        # Unity attend "/servo_joint_target"
        
        target_names = list(self.config.arm_joints) + list(self.config.finger_joints)
        target_positions = [float(action.get(f"{j}.pos", 0.0)) for j in target_names]

        msg = {
            "header": {"frame_id": "map"},
            "name": target_names,
            "position": target_positions
        }
        
        # Envoie directement au topic cible d'Unity (typiquement /servo_joint_target)
        self._ws_server.publish("/servo_joint_target", msg)
        
        return action

    def send_command(self, cmd: str) -> None:
        """
        Spezial-Kommandos werden im reinen SITL-Modus ignoriert oder geloggt.
        """
        print(f"[NemaArm] SITL Kommando empfangen: '{cmd}' (Ignoriert)")

