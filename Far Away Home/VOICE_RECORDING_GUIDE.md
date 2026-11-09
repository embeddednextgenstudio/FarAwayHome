# Far Away Home — American English Voice Recording Guide

## Character voice direction
- **Female companion:** American English, confident and slightly husky, grounded military delivery. Warm and expressive when relaxed. Natural pacing; no exaggerated radio filter.
- **Male player:** American English, low-mid/deep register, calm and steady. Protective without sounding theatrical.
- Record each line as a separate mono WAV or MP3 clip, leaving a little silence at the end. Avoid copyrighted character or actor voice imitation.
- Use the filename suggestions below; Unity accepts imported audio clips in the Inspector.

## Dialogue lines (existing in-game text)

| Topic | Speaker | Suggested filename | Exact line |
| --- | --- | --- | --- |
| How are you feeling? | Female opening | female_feeling_open.mp3 | It's been a long day. How are you holding up? |
| How are you feeling? | Male choice 1 | male_feeling_01.mp3 | Are you alright? |
| How are you feeling? | Female reply 1 | female_feeling_01.mp3 | I'm tired, but I'm still with you. |
| How are you feeling? | Male choice 2 | male_feeling_02.mp3 | We can rest soon. |
| How are you feeling? | Female reply 2 | female_feeling_02.mp3 | I'd appreciate that. Just say when. |
| Is this place safe? | Female opening | female_safe_open.mp3 | I haven't seen anything move, but we should stay alert. |
| Is this place safe? | Male choice 1 | male_safe_01.mp3 | Keep watching. |
| Is this place safe? | Female reply 1 | female_safe_01.mp3 | Understood. I'll keep my eyes open. |
| Is this place safe? | Male choice 2 | male_safe_02.mp3 | I think we're safe. |
| Is this place safe? | Female reply 2 | female_safe_02.mp3 | I hope you're right. |
| About taking a rest | Female opening | female_rest_open.mp3 | That bed looks a lot more comfortable than the floor. |
| About taking a rest | Male choice 1 | male_rest_01.mp3 | Get some sleep soon. |
| About taking a rest | Female reply 1 | female_rest_01.mp3 | Thanks. I could use a break. |
| About taking a rest | Male choice 2 | male_rest_02.mp3 | Not yet. Stay ready. |
| About taking a rest | Female reply 2 | female_rest_02.mp3 | Got it. I'm ready when you are. |
| Our mission | Female opening | female_mission_open.mp3 | We've come this far. We can't give up now. |
| Our mission | Male choice 1 | male_mission_01.mp3 | We'll finish this together. |
| Our mission | Female reply 1 | female_mission_01.mp3 | Together. You can count on me. |
| Our mission | Male choice 2 | male_mission_02.mp3 | Any advice? |
| Our mission | Female reply 2 | female_mission_02.mp3 | Keep moving, watch your corners, and don't waste your ammunition. |

## Optional command voices
The existing CompanionBedSleep component has separate audio slots for FollowCommandSound, RestCommandSound, and WakeCommandSound. Those are separate from the conversation system.

## Unity setup
1. Import generated recordings into `Assets/Audio/Dialogue/Male_Player` and `Assets/Audio/Dialogue/Female_Companion`.
2. Select `MainHub_FemaleSoldier_Companion` and find `CompanionDialogue`.
3. For each Topic, set `Opening Voice` to the female opening clip.
4. For each Choice, set `Player Voice` to the male clip and `Companion Voice` to the female reply clip.
5. Optionally assign `Player Voice Source`; if omitted, the component creates a 2D audio source automatically.
6. Test with Q / Xbox D-pad Up → Talk, then choose a topic and response.

The new dialogue uses player-first sequential playback for choices. Female topic opening lines play when entering a topic. No generated recordings are included in this change.
