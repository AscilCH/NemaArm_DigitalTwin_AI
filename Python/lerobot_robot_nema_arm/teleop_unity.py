"""
teleop_unity.py — LeRobot Teleoperator (Windows SITL Version)
"""

import threading
import time
from dataclasses import dataclass, field
from typing import Any

from lerobot.teleoperators import Teleoperator, TeleoperatorConfig
from .ws_server import UnityWSServer


@TeleoperatorConfig.register_subclass("unity_teleop")
@dataclass
class UnityTeleoperatorConfig(TeleoperatorConfig):
    source_type: str = "jointstate"
    servo_target_topic: str = "/servo_joint_target"
    planned_trajectory_topic: str = "/planned_trajectory"

    arm_joints: list = field(default_factory=lambda: [
        "joint_basis_arm1",
        "joint_arm1_arm2",
        "joint_arm2_arm3",
        "joint_arm3_greifer",
    ])

    connection_timeout_s: float = 30.0


class UnityTeleoperator(Teleoperator):
    config_class = UnityTeleoperatorConfig
    name = "unity_teleop"

    def __init__(self, config: UnityTeleoperatorConfig):
        super().__init__(config)
        self.config = config
        self._ws_server = None
        self._received_first = False
        self._topic = (self.config.servo_target_topic if self.config.source_type == "jointstate" 
                       else self.config.planned_trajectory_topic)

    @property
    def action_features(self) -> dict:
        return {f"{j}.pos": float for j in self.config.arm_joints}

    @property
    def feedback_features(self) -> dict:
        return {}

    @property
    def is_connected(self) -> bool:
        if self._ws_server is None:
            return False
        return self._ws_server.get_latest_message(self._topic) is not None

    @property
    def is_calibrated(self) -> bool:
        return True

    def calibrate(self) -> None:
        pass

    def configure(self) -> None:
        pass

    def connect(self) -> None:
        self._ws_server = UnityWSServer()

        print(f"[Teleop] Warte auf '{self._topic}' via WebSocket...")
        print("[Teleop] Bewege den Arm in Unity um die erste Nachricht zu empfangen...")

        deadline = time.time() + self.config.connection_timeout_s
        while time.time() < deadline:
            msg = self._ws_server.get_latest_message(self._topic)
            if msg is not None:
                self._received_first = True
                break
            time.sleep(0.05)

        if not self._received_first:
            raise TimeoutError(
                f"[Teleop] Keine Nachrichten auf '{self._topic}' "
                f"nach {self.config.connection_timeout_s}s."
            )

        print("[Teleop] Verbunden. Kommandos werden empfangen.")

    def disconnect(self) -> None:
        self._ws_server = None
        self._received_first = False
        print("[Teleop] Getrennt.")

    def get_action(self) -> dict[str, Any]:
        if self._ws_server is None:
            return {f"{j}.pos": 0.0 for j in self.config.arm_joints}

        msg_wrapper = self._ws_server.get_latest_message(self._topic)
        msg = msg_wrapper.get("msg", {}) if msg_wrapper else {}
        
        if not msg:
            return {f"{j}.pos": 0.0 for j in self.config.arm_joints}

        # Unity sends JSON where 'name' is list of names and 'position' is list of floats
        names = msg.get("name", [])
        positions = msg.get("position", [])

        action = {}
        for joint_name in self.config.arm_joints:
            if joint_name in names:
                idx = names.index(joint_name)
                action[f"{joint_name}.pos"] = float(positions[idx])
            else:
                action[f"{joint_name}.pos"] = 0.0

        return action

    def send_feedback(self, observation: dict) -> None:
        pass