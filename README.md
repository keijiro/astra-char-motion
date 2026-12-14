# Astra Character Motion

![A robot demonstrating procedural animation in a Unity test scene](Docs/RobotMotion.gif)

[日本語版](README.ja.md)

## Overview

This Unity experiment explores how far Codex can take a rigged character
from a short gameplay brief. Starting with a Humanoid robot and an on-screen
control guide, Codex used GPT-6.3 Astra to write a playable character controller
and generate full-body motion in C#. The robot uses no prerecorded animation
clips or motion capture data.

Open [Main.unity](Assets/Main.unity) in Unity **6000.7.0f1** and enter Play mode.

| Key | Action |
| --- | --- |
| ← / → | Turn left or right |
| ↑ | Run forward |
| ↓ | Walk backward |
| Z | Jump |
| X | Punch, or hold to alternate punches |

You can punch while running or jumping.

## How the animation works

[RobotController.cs](Assets/Scripts/RobotController.cs) handles input, gravity,
and collisions through Unity's `CharacterController`. After each move, it
measures how far the robot actually traveled and advances the gait cycle by
that distance. When a wall stops the robot, the feet stop cycling too.

[RobotPose.cs](Assets/Scripts/RobotPose.cs) looks up the Humanoid bones through
the `Animator` and computes a new pose every frame.

- **Legs** — Animation curves define hip height, foot placement, lift, and
  pitch. An analytic two-bone inverse kinematics (IK) solver places each knee
  using the hip and ankle positions and the lengths of the thigh and shin.
  It eases the leg into full extension to prevent the knee from snapping.
- **Upper body** — The script drives the torso, head, and arms with explicit
  rotations. It offsets the timing of the hips, shoulders, and arms to give
  the right straight and left hook distinct windups and follow-throughs.
- **Jumping and landing** — The stride phase at takeoff determines which knee
  leads. Vertical speed shapes the airborne pose. On landing, the hips drop
  quickly and recover more slowly.

### How the motion evolved

The three prompts below were originally written in Japanese and are
translated here into English.

#### 1. Character controls and animation

> For now, all I have in this project is a character model. Please animate
> the character and make it playable. Use the on-screen UI as a guide to
> the controls.

In the first session (`6acade5`), Codex worked through the scene in four steps.

1. **Read the controls.** Codex used the on-screen labels to map the arrow
   keys, Z, and X to actions, then inspected the existing camera and obstacles.
2. **Check the rig.** The model origin was at the hips. In the starting pose,
   the soles were about 1.12 m below the floor. Codex measured the Humanoid
   bones and aligned the feet with the ground.
3. **Connect movement and poses.** Codex implemented movement, leg IK, and
   full-body poses, then layered punches over running and jumping.
4. **Play through the scene.** Using a virtual keyboard in Unity Play mode,
   Codex tested simultaneous inputs and jumps onto 1 m and 2 m blocks.
   Backing into a wall pushed the camera inside the robot. Codex adjusted
   the follow camera to rise near walls and checked that it returned to its
   usual position when the robot moved away.

#### 2. Refining the motion

> I've been working on the character animation in this project, but I think
> the character scurries around too much and looks pretty lame. Please make
> the movements look cool and powerful, like those of an action game hero.

In the second session (`d6e6919`), Codex first held the running speed at
4.5 m/s and lengthened each step from 1.25 m to 1.65 m. That gave the robot
more time to extend the trailing leg and lift the opposite knee.

##### Reviewing still frames and measurements

Codex used still images for visual review. It compared screenshots taken
in Unity Play mode from the side and from the player's view behind the robot,
then adjusted the C# code and repeated the tests.

- **Punch silhouette.** From behind, the torso hid the punching arm, and
  the feet barely moved from their standing positions. Codex shifted the
  robot's weight through the feet and hips and adjusted the paths of the
  elbow and the hand pulling back.
- **Arm swing.** During a run, the fist passed close to the knee on the
  same side. After Codex moved the arm swing outside the thigh, the minimum
  distance measured during the test increased from about **4 cm to 21 cm**.
- **Knee motion.** Frame-by-frame measurements showed a sudden change in knee
  angle as the leg straightened. Easing the last few centimeters of extension
  roughly halved that change in the next test.

Codex then rendered a sequence of running, jumping, repeated punches,
backward steps, and turns at 60 fps. To inspect the landing, it used FFmpeg
to select every other frame from 199 through 229 and arrange the 16 frames
in a 4 × 4 grid on a single PNG. The knee briefly popped up after touchdown.
Codex fixed this by preserving the descent pose during the transition to
ground contact.

For a final check of the exported MP4, Codex extracted six frames and
reviewed them together in a 2 × 3 grid. Only the resulting PNG went into
the model's context for this check.

#### 3. Increasing movement speed

> Please make the character move faster.

Codex increased forward and backward speeds by 50% and lengthened the running
step again. At simulated frame rates of 30, 60, and 120 fps, it checked the
forward speed (6.75 m/s), backward speed (2.4 m/s), and jump height (about
2.35 m). It also checked that the feet stopped cycling against a wall.

| Running metric | Initial | Revised | Final |
| --- | ---: | ---: | ---: |
| Speed | 4.5 m/s | 4.5 m/s | 6.75 m/s |
| Distance per step | 1.25 m | 1.65 m | 2.10 m |
| Steps per second | 3.60 | 2.73 | 3.21 |

The longer steps let the final robot cover 50% more ground per second than
the original while taking fewer steps.

## Estimated API cost

At API rates, implementation and testing would cost **$8.50**.
Including Git setup, Git LFS removal, and commits brings the estimate to
**$10.08**. These USD estimates use the two Codex session logs from
December 14, 2026. Actual charges may differ.

| Task | Estimated cost |
| --- | ---: |
| Initial controller, animation, camera, and tests | $2.389 |
| Motion refinement and tests | $4.734 |
| Speed adjustment and tests | $1.375 |
| Git work across both sessions | $1.577 |
| **Total** | **$10.075** |

### Calculation

Both sessions used `gpt-6.3-astra` with `xhigh` reasoning effort. The 144
responses recorded in the logs break down as follows.

| Session | Uncached input | Cached input | Output | Estimated cost |
| --- | ---: | ---: | ---: | ---: |
| Initial implementation and Git setup | 171,503 | 3,876,096 | 18,476 | $3.662 |
| Refinement, speed adjustment, and commit | 152,896 | 9,722,880 | 32,533 | $6.414 |
| **Total** | **324,399** | **13,598,976** | **51,009** | **$10.075** |

The estimate uses [OpenAI Standard API rates](https://developers.openai.com/api/docs/pricing/)
of $8 per million uncached input tokens, $0.40 per million cached input tokens,
and $40 per million output tokens. Output includes reasoning tokens. Totals
are calculated before rounding.

The logs show a **97.67% input cache hit rate**. Pricing the same input
entirely at the uncached rate would bring the total to $113.43. The estimate
excludes separate automated review sessions, local compute, and Unity licensing.
