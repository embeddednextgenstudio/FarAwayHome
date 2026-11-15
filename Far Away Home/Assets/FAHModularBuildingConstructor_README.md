# Modular Sci-Fi Building Constructor V1

## Install and open
Merge this PR, pull, and open your scene in **Edit Mode**. Go to **Tools > Far Away Home > World > Buildings > Modular Building Constructor V1**.

### Extend the existing home with your bed
1. Set **Building mode = ExistingBuilding**.
2. Select the *building root* in the Hierarchy, then click **Use Selected Building**.
3. Create an empty Transform in the scene at the **actual available entrance** and assign it to **Placement anchor**. This prevents the builder from guessing the location from the building bounds.
4. Choose **Door** and **Add Module**. The automatic door is an independent prop; **it does not cut the existing wall**. Position it at an existing opening or use a newly built modular wall section around it.
5. Assign optional opening/closing AudioClips in the constructor **before creating the door**, or directly on the generated `FAHModularSlidingDoor` component afterward.
6. Choose **Room** to build a connected room next to your home, with a door gap on the south side and optional north-side window opening. Set **Local offset** to position it.
7. Your bed and all existing NPCs and props remain where they are. Move them into rooms manually using Unity's Hierarchy/Transform tools.

### Construct a building from scratch
1. Set **Building mode = NewBuilding** and name the building (e.g. `Player Home 02`).
2. Set an optional **Placement anchor** to control origin and rotation, or select a scene object to start nearby.
3. Choose **Room**, set dimensions (width, height, depth), and click **Add Module**.
4. Add more rooms with **Local offset**, aligning their wall edges on the snap grid.
5. Add **Floor**, **Ceiling**, **Wall**, **Door**, **Window**, **Light**, **Empty Furniture Anchor**, or **Empty NPC Home Anchor** modules as needed.
6. Parent your bed, furniture, or NPCs to a suitable room or marker manually. NPC routine integration is a future phase; the markers are ordinary empty Transforms.
7. Save your scene or drag the completed building root from the Hierarchy into your Project to create a prefab.

## Functionality and limitations
- **Room wall openings are real gaps** assembled from separate wall segments. Doors and windows align with these openings on a new modular room.
- **Existing imported meshes are not modified or cut**. A standalone door/window placed against a solid imported wall will not make it traversable. Use an existing entrance or replace a wall segment manually.
- Automatic sliding doors use the Main Camera for player proximity, optional 3D opening/closing AudioClips, and separate moving panels. Sound assets are **not included**.
- All modules are created under `FAH_Modular_Construction` on the chosen building; the builder does not delete existing rooms or previously added modules. Undo is supported.
- The editor uses primitive geometry and simple URP materials; it is a foundation for later prefabs, PBR surfaces, architectural kits, elevators and NPC home/routine integration.
- High module counts can increase GameObject and draw-call counts. Start with one bedroom and entrance.
- The standalone door/window placement direction currently follows the placement anchor's rotation. The facing dropdown is reserved for a future snapping/rotation enhancement; rotate the anchor to orient the module.
- The constructor **does not auto-save** the scene.
- **Not compiled or play-tested in the user's Unity editor.** Check Console and door clearance before saving.
