# NemaArm Digital Twin: Setup Guide

Welcome to the NemaArm Digital Twin AI project! This guide will walk you through pulling the repository, setting up Unity, installing the Python AI environment, and running the live model.

## 1. Clone the Repository
First, you need to pull the project code from GitHub to your local machine.

1. Open your terminal (Command Prompt, PowerShell, or Git Bash).
2. Run the following command:
   ```bash
   git clone https://github.com/YOUR_USERNAME/NemaArm_DigitalTwin_AI.git
   ```
   *(Make sure to replace `YOUR_USERNAME` with the actual GitHub username where the project is hosted).*
3. Navigate into the folder:
   ```bash
   cd NemaArm_DigitalTwin_AI
   ```

## 2. Set Up Unity
The physical physics engine of our robotic arm lives in Unity.

1. Install **Unity Hub** and make sure you have the Unity Editor version **`6000.2.10f1`** installed.
2. Open Unity Hub.
3. Click the arrow next to "Add" or "Open", and select **"Add project from disk"** (or just **"Open"** in newer Hub versions).
4. Navigate to your cloned repository and select the **`Unity`** folder.
5. Open the project. (The first launch might take a few minutes as Unity recompiles the libraries).
6. Once open, find the main scene in the `Assets` folder and open it. Keep the Unity window open.

## 3. Set Up the Python AI Environment
The AI that controls the robot is built on Python using PyTorch and LeRobot.

1. Open a terminal and navigate to the `Python` folder inside the cloned repo:
   ```bash
   cd NemaArm_DigitalTwin_AI/Python
   ```
2. Create a virtual environment to keep dependencies clean:
   ```bash
   python -m venv .venv
   ```
3. Activate the virtual environment:
   - **Windows:** `.venv\Scripts\activate`
   - **Mac/Linux:** `source .venv/bin/activate`
4. Install the required dependencies:
   ```bash
   pip install torch torchvision numpy opencv-python pygame websockets draccus
   ```
5. Install Hugging Face's LeRobot (which contains the ACT neural network architecture):
   ```bash
   pip install lerobot
   ```

## 4. Run the Live AI!
Now that everything is installed, it's time to let the AI take the wheel.

1. **Start Unity:** Go back to your Unity Editor and press the **Play (▶)** button at the top. The scene will start, and the robot will wait for a connection.
2. **Start the AI:** In your activated Python terminal, run the evaluation script:
   ```bash
   python evaluate_act_unity.py --policy InfectV22/nema_act_model_gamepad
   ```
3. **Watch the Magic:** The script will automatically download the pre-trained neural network from Hugging Face, connect to Unity via WebSockets, and take control of the robot arm. You will see it autonomously grab the cube and drop it in the bucket!

> [!TIP]
> **Want to record your own data?**
> If you have an Xbox or PlayStation controller plugged in, you can record new training data by running:
> `python create_dataset_gamepad.py --repo_id my_new_dataset --task "drop cube in bucket"`
