# VR Public-Speaking Trainer

A VR exposure trainer for practicing presentations in a low-stakes setting. The user stands on a stage in front of a virtual audience that reacts in real time to their pacing and pauses: attentive listening, slouching and phone checking, murmuring, and applause at the end.

**Platform:** Meta Quest (Unity 6, OpenXR + XR Interaction Toolkit)

## Team

Solo project.

| Member | Role |
|---|---|
| Ismoilov Diyorbek (250487) | Everything: XR setup and Quest build, audio and pacing logic, audience behaviour, scene, UI and comfort settings |

## Problem and use case

Many students are anxious about speaking in public, and opportunities to practise in front of a real audience are limited and stressful. Rehearsing alone gives no feedback on delivery, such as rushing without pauses or long awkward silences. VR lets users rehearse in front of a believable audience whose reactions can be controlled and gradually intensified (exposure training), with no real social cost.

**Target users:** students and young professionals preparing for presentations, interviews or defenses.

## How it works

1. **MicInput** reads the headset microphone and computes RMS loudness every frame. Above a threshold = speaking; below a lower threshold for 0.3 s = silence (hysteresis, so gaps between words are not counted as pauses).
2. **AudienceManager** turns pacing into an *Engagement* value (0–1):
   - well-timed pauses (0.6–2.5 s) → engagement rises
   - long silences (> 4 s) → engagement drops; audience fidgets and murmurs
   - talking non-stop for more than 30 s ("rushing") → slow drop
   - it also records session statistics (time, good pauses, long silences, average engagement)
3. **ProceduralAudienceMember** animates each audience figure: leaning in and looking at the speaker when engaged; slouching, glancing away or checking a "phone" when bored; murmuring to a neighbour; clapping. Each figure has its own random timing so the crowd never moves in sync.
4. **Comfort level** (Low / Medium / High) caps how negative the audience can become, so beginners start with a friendly crowd.
5. **StatusHUD** is a world-space speaker monitor (left of the speaker, below eye level) showing state, live engagement, mic status and current pause, and a feedback summary after the talk.
6. **SessionInput** maps the controls with the Input System.

## How to build and run

**Requirements:** Unity 6 LTS with Android Build Support (OpenJDK, Android SDK & NDK), Meta Quest 2/3 in Developer Mode.

1. Clone the repo and open the project folder in Unity Hub.
2. Open `Assets/Scenes/MainStage.unity`.
3. (Optional) Rebuild the scene with **VR Trainer > Build Lecture Hall** in the Unity menu bar.
4. Press **Play** to test in the Editor (uses the laptop microphone).
5. For Quest: `File > Build Profiles` → **Android** → Switch Platform; `Project Settings > XR Plug-in Management > Android` → **OpenXR** + **Meta Quest** feature group; connect the headset via USB and **Build And Run**. Allow microphone access on first launch.

**Controls**

| Action | Meta Quest | Editor |
|---|---|---|
| Start talk | A (right controller) | F1 |
| End talk (applause + feedback) | B (right controller) | F2 |
| Change comfort level | X (left controller) | F3 |

## Current features

- [x] Lecture hall scene (one-click builder: VR Trainer > Build Lecture Hall)
- [x] Microphone-based speech / pause detection
- [x] Pacing → engagement model
- [x] Procedural audience: attentive, slouching, phone checking, murmuring, applause
- [x] Comfort intensity setting (Low / Medium / High)
- [x] Speaker HUD with live engagement and post-talk feedback
- [ ] Deployment tested on Meta Quest
- [ ] In-VR settings menu (audience size, comfort level)
- [ ] Murmur and applause sound clips
- [ ] Usability testing with real users

## Plan until Week 15

| Weeks | Goal |
|---|---|
| 8 | Checkpoint: working prototype, Quest build |
| 9–10 | In-VR settings menu (audience size, comfort level); murmur and clap sounds |
| 11 | Richer audience: rigged characters (Mixamo) or better procedural poses |
| 12 | Usability test with 5–8 classmates (SUS questionnaire) |
| 13 | Comfort and ethics: gradual intensity, pause / safe exit, no sudden loud sounds |
| 14 | Fixes from testing, performance on Quest, final build |
| 15 | Final presentation and live demo |
