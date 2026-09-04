# NemaArm Digital Twin: Setup Guide

Welcome to the NemaArm Digital Twin AI project! This guide will walk you through pulling the repository, setting up Unity, installing the Python AI environment, and running the live model.

## 1. Clone the Repository
First, pull the project code from GitHub to your local machine.

1. Open your terminal (Command Prompt, PowerShell, or Git Bash).
2. Run the following command:
   ``bash
   git clone https://github.com/AscilCH/NemaArm_DigitalTwin_AI.git
   ``
3. Navigate into the folder:
   ``bash
   cd NemaArm_DigitalTwin_AI
   ``

## 2. Set Up Unity
The physical physics engine of our robotic arm lives in Unity.

1. Install **Unity Hub** and make sure you have the Unity Editor version **6000.2.10f1** installed.
2. Open Unity Hub.
3. Click **"Add project from disk"** (or just **"Open"**).
4. Navigate to your cloned repository and select the **Unity** folder.
5. Open the project. (The first launch might take a few minutes as Unity recompiles the libraries).
6. Once open, find the main scene in Assets/Scenes/SampleScene.unity and open it. 
7. In the Hierarchy, click on the **NetworkManager** object. In the Inspector, verify that the RosConnector script has osPort set to **9091**.
8. Keep the Unity window open.

## 3. Set Up the Python AI Environment
The AI that controls the robot is built on Python using PyTorch and LeRobot.

1. Open a terminal and create a virtual environment (we recommend conda):
   ``bash
   conda create -n dtwin python=3.10
   conda activate dtwin
   ``
2. Install PyTorch (CUDA recommended if you have an Nvidia GPU):
   ``bash
   pip3 install torch torchvision torchaudio --index-url https://download.pytorch.org/whl/cu118
   ``
3. Install dependencies:
   ``bash
   pip install draccus websockets opencv-python huggingface_hub pygame
   ``
4. Install **LeRobot** from the specific compatible commit used for training:
   ``bash
   cd ..
   git clone https://github.com/huggingface/lerobot.git
   cd lerobot
   git checkout 7de2e4c1efb27d7d678947349dba0d81b61205d0
   pip install -e .
   cd ../NemaArm_DigitalTwin_AI
   ``

## 4. Run the Live AI!
Now that everything is installed, it's time to let the AI take the wheel.

1. Navigate to the Python folder:
   ``bash
   cd Python
   ``
2. Run the evaluation script:
   ``bash
   python evaluate_act_unity.py --policy InfectV22/nema_act_model_extended
   ``
   Wait until you see: [NemaArm] Warte auf '/joint_states' via WebSocket (Port 9091)...
3. Go back to your Unity Editor and press the **Play** button at the top!
   
The script will automatically download the pre-trained neural network from Hugging Face, connect to Unity via WebSockets, and take control of the robot arm.
