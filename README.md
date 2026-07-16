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
