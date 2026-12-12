# Public Speak Trainer

**A VR public-speaking coach for Meta Quest 3.** You pick a room, from a small classroom to a job interview or a dark auditorium, and give your talk to a virtual audience. The audience **reacts in real time to how you speak**. Afterwards you get a report on your pace, voice, pauses and eye contact.

Everything runs **on the headset, offline**: speech analysis, audience behaviour, sounds and UI are all done in code.

![Main stage](docs/images/main-stage.png)

> 🎬 **Demo video:** *(link coming soon)* &nbsp;·&nbsp; 📦 **Try it:** download the APK from [Releases](../../releases)

**Built with:** Unity 6 · URP · OpenXR · XR Interaction Toolkit · Input System · TextMeshPro · C#
**Author:** Diyorbek Ismoilov (solo project; started in the AR/VR Systems course, then extended for this portfolio)

---

## Rooms

You start **outside on a campus courtyard** and choose where to practise. A short "blink" takes you into the room, and your speaker monitor and notes board come with you.

| | Room | Audience | Difficulty |
|---|---|---|---|
| ![Classroom](docs/images/classroom.png) | **Classroom**: rows of desks, a whiteboard, daylight | 12 | Easy |
| ![Job interview](docs/images/job-interview.png) | **Job interview**: three interviewers behind a table | 3 | Medium |
| ![Lecture hall](docs/images/lecture-hall.png) | **Lecture hall**: university hall with tiered seating | 10 | Medium |
| ![Main stage](docs/images/main-stage.png) | **Main stage**: dark auditorium, red round carpet, spotlight on you | ~40 | Hard |

Every room has its own lighting, fog and **acoustics** (reverb zones: a dry office, an echoing auditorium).

---

## Features

### 🎤 It listens to *how* you speak
- **Pauses:** a well-timed pause (0.6–2.5 s) raises the audience's interest; silences longer than 4 s lose them.
- **Pace:** an estimate of words per minute, both **live** (over the last 15 s) and for the whole talk.
- **Voice variety:** pitch tracking detects a flat, monotone voice.
- **Volume:** warns you if you are too quiet for the back row.

### 👀 It knows where you look
- Your head direction is tracked against the left, middle and right of the audience. **Ignored people get bored.**
- After the talk, an **eye-contact map** shows every seat from above, coloured from red (ignored) to green (looked at).

### 🧑‍🤝‍🧑 A living audience
- Mixamo characters with extra body language added in code: **leaning in, nodding after a good pause, looking away, yawning, checking a phone** (with a glowing screen), slumping.
- Every seat gets its **own look**: height, hair colour, glasses, caps and beanies, so 6 base models read as a varied crowd.
- **Spatial sound** from each seat: murmurs, coughs (more often when the audience is bored) and applause from every person, all **generated in code**, with no audio files.
- **Mood rings** under each person (green, yellow, red) and floating reactions: "!" after a good pause, "?" after a long silence, "Zzz" when someone is bored.

### 🏋️ Realistic practice
- **Q&A after the talk:** someone raises a hand and asks a question, drawn from your own question list or built from your talk's sections. The app measures how fast you start answering and how long you answer.
- **Distractions** (exposure training): a phone rings, a door bangs, people whisper. The app checks whether you keep going.
- **Warm-up:** guided box breathing with a breathing ring, to calm nerves before the talk.
- **Live coaching tips:** "Nice pause!", "Look left - they feel ignored", "Slow down a little", "30 seconds left".
- **Notes board** (teleprompter) and a **speaker monitor** with a live engagement bar, timer, pace and gaze.

### 📊 Feedback and progress
- An animated **report**: a grade, an engagement-over-time chart with long silences marked, and cards for pace, voice, volume, eye contact and Q&A.
- **Listen to your talk:** a playback with a playhead running over the engagement chart, so you hear exactly where you lost the audience. Audio stays in memory only and is never saved.
- **Progress page:** your last 10 talks, best score and trend, saved on the device.
- **10 badges** to unlock (Pause master, Eye contact pro, Tough crowd, Unshakeable…), confetti for personal bests.

### ✨ Polish
- A floating VR menu with laser pointer, **controller haptics**, staggered animations, a countdown ring, and tag-along placement (it follows you if you turn away).
- Settings saved between sessions: audience mood (Friendly / Normal / Strict), audience size, talk length goal, number of questions, notes board, live tips.

---

## How it works

```mermaid
flowchart LR
    Mic[MicInput<br/>RMS loudness, speaking / silence] --> VA[VoiceAnalyzer<br/>syllables, pitch, volume]
    Mic --> AM[AudienceManager<br/>engagement model, session stats]
    Head[Headset camera] --> GT[GazeTracker<br/>L / C / R zones, per-seat contact]
    GT --> AM
    VA --> AM
    AM --> People[MixamoAudienceMember<br/>+ AudienceBodyLanguage<br/>+ AudienceLooks]
    AM --> FX[AudienceFX<br/>mood rings, reactions, confetti]
    AM --> Coach[CoachToasts<br/>live tips]
    AM --> Monitor[StageMonitor<br/>live HUD + summary]
    AM --> QA[QuestionTime<br/>Q&A practice]
    AM --> SD[StageDirector<br/>room tone, distractions, spotlight]
    Menu[StartMenu<br/>pages, report, progress, badges] --> AM
    Rooms[PracticeRooms<br/>campus + 4 rooms, blink travel] --> Menu
    Sounds[ProceduralSounds<br/>claps, murmurs, ringtone, birds…] --> People
    Sounds --> SD
```

**Interesting parts:**

- **Pace without speech recognition.** Each syllable is a small bump in loudness. `VoiceAnalyzer` smooths the loudness curve in 10 ms steps and counts peaks that rise at least ~8 dB above the dip before them, then divides by ~1.5 syllables per word. Tested offline on synthetic speech at 100–250 wpm in two voices, it counted syllables within about **10% on average**.
- **Pitch detection.** A normalised autocorrelation (how well the signal matches a shifted copy of itself) over a 64 ms window finds the voice's pitch. Its spread in semitones measures how lively the voice is. On test tones the detected pitch was exact (120 Hz → 120 Hz, and a one-octave glide gave 3.4 semitones against 3.5 expected). The analyzer downsamples to ~16 kHz, so it is cheap at any microphone rate.
- **Engagement model.** One shared value (0–1) moved by pauses, silences, rushing and eye contact, plus a per-person penalty when their side of the room is ignored. A comfort "floor" stops Friendly audiences from getting too harsh.
- **Body language on any rig.** After the Animator poses a character, `LateUpdate` adds small rotations: arms are *aimed* (the upper arm and forearm are turned to point in a wanted direction), which works for any humanoid without knowing its bone axes. Hips are pinned to the generated chair so clips never push people into the seat.
- **Zero-asset audio.** Applause is a sum of noise bursts per person with their own tempo; murmurs are noise shaped by moving vowel-like resonances; plus coughs, a ringtone, a door bang, wind, birds and UI chimes. Everything is generated at start-up.
- **Rooms from code.** `RoomKit` builds rooms from primitives with cached materials, lights and reverb zones; audience members for new rooms are copies of the hall's characters, so no extra assets are needed.

Most systems create themselves at runtime (`RuntimeInitializeOnLoadMethod`), so the scene needs no extra setup.

---

## Controls

| Action | Meta Quest | Editor |
|---|---|---|
| Point / press menu buttons | Right controller laser + trigger | Mouse, or ↑ ↓ + Enter |
| Start talk | A | F1 |
| Finish talk / next question | B | F2 |
| Change audience mood | X | F3 |
| Next / previous note | Right stick ← → | ← → |

## Build and run

**Requirements:** Unity **6000.0.84f1** (Unity 6) with Android Build Support; Meta Quest 2/3/Pro in Developer Mode.

1. Clone the repo and open it in Unity Hub.
2. Open `Assets/Scenes/MainStage.unity` and press **Play** to try it in the Editor (uses your computer's microphone).
3. For Quest: `File > Build Profiles` → **Android**; `Project Settings > XR Plug-in Management > Android` → **OpenXR** with the **Meta Quest** feature group; connect the headset and **Build And Run**. Allow microphone access on first launch.

Your own talk notes and expected questions: select **Teleprompter** in the Hierarchy and edit **Cards** and **Audience Questions** in the Inspector.

## Project structure

```
Assets/Scripts/
  Audience     AudienceManager, MixamoAudienceMember, AudienceBodyLanguage, AudienceLooks, AutoChair, AudienceFX
  Speech       MicInput, VoiceAnalyzer, GazeTracker
  Practice     QuestionTime, StageDirector, CoachToasts, TeleprompterBoard
  UI           StartMenu, StageMonitor, SessionInput
  Rooms        PracticeRooms, RoomKit, KeepInHall
  Data         SessionHistory, Achievements
  Audio        ProceduralSounds, SoundBank
  Editor/      one-click builders for the lecture hall and the Mixamo audience
```

About 5,800 lines of C# in 28 runtime scripts.

## What I learned

- Designing **real-time signal processing** (loudness, syllable peaks, autocorrelation pitch) that is accurate enough and cheap enough for a standalone headset, and **testing it outside Unity** with generated speech and tones.
- Building **VR UI that feels good**: world-space menus, laser pointing, haptics, comfortable "blink" travel and tag-along panels.
- Making characters feel alive with **procedural animation layered on top of motion capture**.
- Structuring a growing Unity project into small, focused components that **create themselves at runtime**, and keeping pure logic (voice, gaze, sound generation) free of `UnityEngine` so it can be tested.
- Working with **Git branches** to develop a large upgrade (`portfolio`) without breaking the original course version.

## Roadmap

- Replace the code-built rooms with realistic models and Poly Haven textures (CC0).
- Optional speech-to-text for filler-word ("um", "uh") detection.
- Unit tests for `VoiceAnalyzer` and `GazeTracker` with GitHub Actions.

## Credits

- Characters and seated animations: [Mixamo](https://www.mixamo.com) (Adobe).
- Unity VR template (XR Interaction Toolkit starter assets).
- Everything else (rooms, sounds, UI, audience behaviour): built in code for this project.
