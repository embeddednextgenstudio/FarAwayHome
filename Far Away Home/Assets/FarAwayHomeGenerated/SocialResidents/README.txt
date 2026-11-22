Far Away Home — Meridian neighbors milestone

Launch and controls
Open Assets/Main_Scene.unity in Unity 6000.6.4f1 and enter Play.
Allow the ten resident UMA models to finish building after startup.
F6 opens Meridian Neighbors: profiles, phone conversations, opinions, agreed plans, and recent NPC-to-NPC encounters/calls.
G talks to an available nearby resident or woman (within four metres).
F6 > Allies & neighbors lists existing women and companions. Some will be occupied or sleeping; wake/rest them using the existing companion controls as appropriate.
M map also lists each named resident's home. Existing companion phone, dev mode, photo mode, vehicles, weapon systems and free roam are retained.

Residents and homes (adapted to existing enterable buildings)
Elias Ward — Tern Hotel, garage-side apartment; taxi work; patient, dependable, sometimes overcommitted.
Mateo Cruz — Ashline Depot, workshop bungalow; repairs/racing; charming and competitive.
Noah Bennett — Porous Gardens, garden cottage; supplies; thoughtful and reserved.
Idris Cole — Gannet Station, station-side flat; police support; protective and direct.
Theo Park — Lumen Canteen, café studio; catering; sociable, witty, prone to overcommitting.
Gabriel Shaw — Vesper Lodge, outskirts cabin; recovery; quiet and practical.
Rafiq Haddad — Salt Market, market townhouse; market errands; generous and ambitious.
Julian Mercer — Fathom Records, rehearsal loft; performance; playful and expressive.
Owen Pike — Kestrel Yard, salvage house; repairs; blunt and loyal.
Darius Vale — Iris Tower, main-road apartment; security; disciplined and guarded.

Each residence uses the existing entrance, two playable floors/lift and bathroom facilities. The adapted ground-floor interior has a personal desk, bed, storage and return point. Short NavMesh threshold links and a resident door override let residents pass the existing closed doors. No new roads or real-time lights were added.

How to try the relationship scenario naturally
Meet an ally or woman and ask about her day. Help sort supplies together: remain nearby for eight seconds to receive credit.
Ask Elias to help the same person through his shared-contact options. His actor must reach her and actually spend time helping before her history changes.
Invite someone to a café outing; agreed plans appear in the journal with colony time. Be present at the meeting location when it begins. Both participants' attendance is checked before granting kept-promise/time-together history.
Her invitation preference can favor Maximus, favor Elias, stay friendly with both, or decline both. Familiarity, trust and attraction are separate. Positive menu spam is capped; insults, pressure, aggression and missed agreed plans have consequences. An apology does not erase the remembered harm.
NPCs introduce themselves nearby, find common interests, call known contacts and propose plans. Women can initiate calls too. Participants check availability and may decline. Calls and replies are in the neighborhood journal. Male residents show a phone-hand pose.

Save behavior
Existing FreeRoam save/unlock schema is unchanged.
New social data: Application.persistentDataPath/FarAwayHome.SocialResidents.v1.json, with atomic replacement and a .bak copy. Includes observer/actor histories, clock, plans, NPC earnings/contracts and a bounded call journal. Future or unreadable versions are protected from overwrite.
Companion identities reuse stable designer-slot/scene identities; recruiting a street NPC retains her resident identity. Previously saved recruitment is restored; a known negative boundary can refuse a new recruitment request.

Convai
As requested, this milestone uses fallback dialogue until Convai is configured. Elias has a temporary local system-voice greeting and audio-reactive jaw motion. This is not phoneme/viseme alignment and is not a final male voice performance.
Assets/FPS/Scripts/Gameplay/Resources/SocialResidents.prefab contains the SocialConvaiPrototype component.
For later live use: configure Convai Project Settings credentials and required scene components, set EliasCharacterId, and author the SDK's "Schedule outing" action with target Maximus in the character's Actions configuration. The bridge supplies recent plans/history through DynamicContext and turns a recognized action into a UI proposal; only explicit player confirmation invokes validated schedule logic. It never interprets transcript text as money or relationship commands.
No valid Convai authentication/character ID was available and no live service call was made.

Scope and remaining work
This is a first playable social/routine milestone, not a completed economy or polished cinematic NPC package.
Jobs share eligibility, commitment, location/completion and payout records; NPC shifts earn their own money off-screen. Fully playable taxi fares, races, police pursuit missions and player economy integration remain later work, as requested.
Ambient NPC conversations are currently subtitles with a small set of situation lines. Only Elias has a new spoken fallback greeting; other bespoke performances, richer gesture animations and activity-specific sports/cinema choreography remain.
The new social directory uses keyboard/mouse (F6/G); dedicated controller navigation remains to be added. Existing companion commands remain available.
No standalone build or 60 FPS certification in this pass. Runtime actors are bounded to ten; distant rendering/navigation resolves off-screen, and histories are bounded.

Source locations
Core and runtime: Assets/FPS/Scripts/Gameplay/Social*.cs, ResidentDoorAccess.cs.
Convai adapter: Assets/FarAwayHomeSocial/Convai.
Configuration: Assets/FPS/Scripts/Gameplay/Resources/SocialResidents.prefab.
Generated greeting: Assets/FarAwayHomeGenerated/SocialResidents/Elias greeting.wav.
Verification: Library/SocialResidentVerification.
