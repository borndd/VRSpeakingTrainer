# VR Public-Speaking Trainer

A VR exposure trainer for practicing presentations in a low-stakes setting. The user stands on a stage in front of a virtual audience of NPC avatars that react in real time to their pacing and pauses: attentive listening, fidgeting, murmuring, and applause at the end.

**Platform:** Meta Quest (Unity, OpenXR + XR Interaction Toolkit)

## Team

| Member | Role |
|---|---|
| Name 1 | Team lead, XR setup & Quest build |
| Name 2 | Audience behaviour (animations, AudienceMember) |
| Name 3 | Voice analysis & pacing logic (MicInput, AudienceManager) |
| Name 4 | Environment, UI & comfort settings |

## Problem and use case

Fear of public speaking is very common, and practice opportunities with a real audience are limited and stressful. VR lets users rehearse in front of a believable audience whose reactions can be controlled and gradually intensified (exposure training), with no real social cost.

**Target users:** students and professionals preparing for presentations, interviews, or talks.

## How it works

1. The headset microphone measures loudness (RMS) to detect speaking vs. silence.
2. Pacing rules turn that into an audience *Engagement* value (0–1):
   - well-timed pauses (0.6–2.5 s) → engagement rises
   - long silences (> 4 s) → engagement drops, audience fidgets and murmurs
   - talking non-stop > 30 s ("rushing") → slow drop
3. Each NPC blends between bored and attentive animations based on engagement, with individual random variation so the crowd does not move in sync. Attentive NPCs turn their heads toward the user.
4. An **Intensity** (comfort) setting caps how negative the audience can become, so beginners start with a friendly crowd.
5. Ending the session triggers staggered applause.

## How to build and run

**Requirements:** Unity 6 LTS, Android Build Support, Meta Quest 2/3 in Developer Mode.

1. Clone the repo and open the project folder in Unity Hub.
2. `File → Build Profiles` → switch platform to **Android**.
3. `Project Settings → XR Plug-in Management → Android`: enable **OpenXR** with the **Meta Quest** feature group.
4. `Project Settings → Player → Android`: microphone permission is requested at runtime.
5. Connect the Quest via USB, open `Assets/Scenes/MainStage.unity`, then **Build And Run**.

To test in the Editor without a headset, use the XR Device Simulator.

**Controls:** A = start presentation, B = end presentation (applause).

## Current features

- [x] Stage scene with seated audience
- [x] Microphone-based speech / pause detection
- [x] Pacing → engagement model
- [x] NPC reactions: attentive, fidgeting, murmuring, applause
- [x] Comfort intensity setting
- [ ] In-VR menu to choose intensity and audience size
- [ ] Post-session feedback (pauses, speaking time)
- [ ] Usability testing with real users

## Plan until Week 15

| Weeks | Goal |
|---|---|
| 9–10 | In-VR settings menu, audience size options, better audio |
| 11–12 | Post-session feedback screen; usability testing with classmates |
| 13 | Comfort & ethics review: intensity ramping, safe exit button |
| 14–15 | Polish, final build on Quest, final presentation |
