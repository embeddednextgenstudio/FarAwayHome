# Nova's Gun Shop

Open `Assets/Main_Scene.unity` in Unity, then use **Tools > Far Away Home > Install NPC Gun Shop + Credits**. This creates a physical sci-fi armory near the FPS player, with walls, a roof, an open doorway, sales counter, illuminated weapon display shelves, and a distinct Futuristic Girl Green shopkeeper named Nova and a wallet to the player, configures available FPS weapon prefabs, and adds rewards to existing HoverBots.

Walk within 3 meters of Nova and press **E** to open the shop. Click **Buy** to spend credits and add a weapon to the existing nine-slot FPS inventory. Press E or Escape to close. Weapons already owned can't be bought twice; full inventories automatically receive a refund.

By default you start with 100 credits and gain 25 per killed bot (configurable per enemy). The wallet saves credits using PlayerPrefs on the local computer. Gun ownership is *not* saved across game sessions. Purchases can be changed through the NPC's Stock list in the Inspector.

The scene installer is repeatable, and existing scene enemies will not receive duplicate reward components. Horde-spawned bots receive rewards through MainHubEnemyVariant. For any other runtime-spawned enemy prefabs, attach GunShopEnemyReward to the prefab.

**Caveats:** Unity must open and compile the project before this installer can run. Scene geometry, character position, and camera/UI layout should be play-tested in Unity. The rewards module tracks whether a player dealt damage; it does not currently distinguish the final hit from an earlier player hit.

If you ran the older installer, **run the menu command again**: it replaces only the old Nova shopkeeper (not the companion), and builds the armory. Move `MainHub_Nova_Armory` in the Hierarchy to reposition the whole building and merchant together. The physical shop uses generated primitive geometry and project-owned material assets; you can replace it with an art prefab later.
