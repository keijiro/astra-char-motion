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

In the first session (`6acade5`), Codex implemented the controls,
leg IK, and follow camera. It tested the keys in Play mode and inspected
screenshots to adjust foot contact and camera placement near walls.

#### 2. Refining the motion

> I've been working on the character animation in this project, but I think
> the character scurries around too much and looks pretty lame. Please make
> the movements look cool and powerful, like those of an action game hero.

In the second session (`d6e6919`), Codex reviewed frame sequences from the
side and rear, measured knee motion and fist-to-knee clearance, and adjusted
the curves and poses.

#### 3. Increasing movement speed

> Please make the character move faster.

In the same session, Codex increased movement speed by 50% and tested the
result at simulated frame rates of 30, 60, and 120 fps.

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
