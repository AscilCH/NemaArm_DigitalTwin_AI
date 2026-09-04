# Teaching an AI to Control a Robot Arm in Unity

A summary of our journey to get the ACT (Action Chunking with Transformers) AI model working in a Digital Twin environment.

## 1. The Keyboard Struggle
**The Setup:** We first tried teaching the robot by recording ourselves controlling it with a computer keyboard. 

**The Problem:** Keyboard keys are "all or nothing"—you are either pressing them or you aren't. This made the recorded movements very jerky and robotic. On top of that, our task was simply "pick up the cube," but we didn't give the AI a specific place to drop it, which caused a lot of confusion.

**What we tried:** We thought the AI just needed more practice or better settings. 
- We doubled the recorded data from 50 to 100 episodes.
- We tweaked the AI's learning rate and training steps.
- We tried both training from scratch and fine-tuning an already smart model.

**The Result:** Nothing worked. The AI still produced jerky movements or failed completely. We realized that no amount of extra data or setting changes could fix the fact that keyboard movements are too choppy for this AI to learn from. 

## 2. Defining a Clear Goal (The Bucket)
**The Fix:** We added a wooden bucket to the Unity scene.

**Why it helped:** Instead of the AI getting confused about where to drop the cube, it now had a highly visible, permanent target. The objective became crystal clear: "Grab the yellow cube and drop it in the bucket." This made the training data much more consistent.

## 3. The Gamepad Breakthrough
**The Fix:** We threw away the keyboard and used a Gamepad (like an Xbox or PlayStation controller) to control the arm.

**Why it worked:** Joysticks provide smooth, analog inputs rather than "on/off" button presses. The new data we recorded was finally fluid and human-like. Because the ACT AI is specifically designed to predict smooth, continuous curves of motion, this single change was the ultimate breakthrough. The AI immediately understood and copied our movements.

## 4. Final Bugs (Live Evaluation)
Once the AI was successfully trained, getting it to actually control the live robot in Unity came with a few final code bugs we had to squash:

- **The "Frozen" Robot:** 
  - *Bug:* When we turned the AI on, the robot just stood perfectly still. 
  - *Fix:* We forgot to translate the numbers! The AI was trained on scaled numbers (e.g., between -1 and 1), but we were feeding it raw Unity angles. Once we scaled the live numbers to match the training data, the robot woke up.

- **The "Slow Motion" Robot:** 
  - *Bug:* The robot started moving, but at 1% speed, constantly stuttering. 
  - *Fix:* The AI has a built-in filter that was trying to heavily over-smooth its own movements. We turned the filter off and told the AI to confidently execute 50 steps at normal speed before looking at the camera again.

- **The "Scrambled Brain" Bug:** 
  - *Bug:* After fixing the speed, the robot suddenly curled up into a ball and crashed into the table!
  - *Fix:* A silly coding mistake. We accidentally sorted the names of the robot's motors alphabetically in Python. This meant the AI thought the "Base" motor was the "Arm" motor, and the "Arm" motor was the "Fingers", completely scrambling its brain. We stopped sorting them alphabetically, and the robot finally worked flawlessly!

## 5. Hugging Face Datasets & Models

Throughout this project, all our datasets and trained models were uploaded and hosted on Hugging Face under the profile **[InfectV22](https://huggingface.co/InfectV22)**. Here is a breakdown of the key files:

### ?? The Final Gamepad Version (Successful)
- **Dataset:** [InfectV22/nema_gamepad_27_episodes](https://huggingface.co/datasets/InfectV22/nema_gamepad_27_episodes)
  - **What it is:** The final, high-quality dataset recorded using an Xbox/PlayStation gamepad.
  - **Why it matters:** Contains 27 episodes of perfectly smooth, continuous analog joystick inputs. This was the turning point of the project.
- **Model:** [InfectV22/nema_act_model_gamepad](https://huggingface.co/InfectV22/nema_act_model_gamepad)
  - **What it is:** The final ACT model trained purely on the Gamepad dataset.
  - **Result:** This is the model that successfully and autonomously grabs the cube and drops it into the bucket in our evaluation videos.

### ?? The Keyboard Attempts (Failed Experiments)
Before discovering the gamepad solution, we experimented heavily with keyboard inputs. While they ultimately failed due to jerky movements, they were crucial learning steps:
- **Datasets:** 
  - [InfectV22/mon_dataset_merged_101](https://huggingface.co/datasets/InfectV22/mon_dataset_merged_101) & [InfectV22/nema_pick_place_101_episodes](https://huggingface.co/datasets/InfectV22/nema_pick_place_101_episodes) - We tried scaling up the data massively to 101 episodes (over 10,000 frames) to see if more data would fix the jitter. It didn't.
  - [InfectV22/nema_test_50_episodes_v3](https://huggingface.co/datasets/InfectV22/nema_test_50_episodes_v3) (and earlier sessions 1-5) - Our initial smaller test batches.
- **Models:**
  - [InfectV22/nema_act_model_101eps_v2](https://huggingface.co/InfectV22/nema_act_model_101eps_v2) & [InfectV22/nema_act_model_101eps](https://huggingface.co/InfectV22/nema_act_model_101eps) - Models trained on the massive 101-episode keyboard datasets. We experimented with different learning rates and training steps here.
  - [InfectV22/act_nema_model_v2](https://huggingface.co/InfectV22/act_nema_model_v2) - Models where we attempted to fine-tune an existing pre-trained model rather than training from scratch.

## 6. How to Run the Project (Setup Instructions)

If you have just cloned this repository and want to get the Digital Twin running, follow these steps exactly.

### Prerequisites
1. **Unity 6** (Specifically 6000.2.10f1 or compatible)
2. **Python 3.10 or 3.11** (We highly recommend a Conda environment)
3. The correct version of the **LeRobot** library (see below)

### Step 1: Python Setup
Open your terminal (Anaconda Prompt or PowerShell) and create a new environment:
``bash
conda create -n dtwin python=3.10
conda activate dtwin
``

Install PyTorch (CUDA recommended if you have an Nvidia GPU):
``bash
pip3 install torch torchvision torchaudio --index-url https://download.pytorch.org/whl/cu118
``

Install the **LeRobot** library. Since we use a specific older version of LeRobot for compatibility with our custom ACT model, you must point evaluate_act_unity.py to your local lerobot/src folder. 
Ensure you have the required dependencies:
``bash
pip install draccus websockets opencv-python huggingface_hub
``

### Step 2: Running the Evaluation Script
Navigate to the Python folder in this repository:
``bash
cd Python
``

Run the evaluation script. This will start the WebSocket server on port 9091 and load the final HuggingFace ACT model:
``bash
python evaluate_act_unity.py --policy InfectV22/nema_act_model_extended
``

Wait until the terminal outputs:
> [NemaArm] Warte auf '/joint_states' via WebSocket (Port 9091)...

### Step 3: Connect Unity
1. Open Unity Hub and Add this repository folder as a project.
2. Open the scene located at Assets/Scenes/SampleScene.unity.
3. In the Unity Hierarchy, verify the **NetworkManager** object has osPort set to 9091 in the RosConnector component.
4. Hit the **Play** button in Unity!

Unity will automatically connect to your Python script, stream the camera images and joint states, and the ACT AI will instantly take over and move the arm!

### Automatic Evaluation Logging
The project now includes an automatic EvaluationManager. When the AI closes the gripper, Unity automatically registers a "Pick Attempt". At the end of the episode, a CSV file (Interactive_Evaluation.csv) is updated with the X/Y/Z coordinates, Rotations, Step count, and Pick Tries!
