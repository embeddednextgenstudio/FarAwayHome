using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    internal sealed class RecoveredEnemyGoods : MonoBehaviour
    {
        PlayerInputHandler input;
        Material finish;
        bool clothing, collected;

        internal static void Drop(Health enemy, PlayerCharacterController player, bool clothing)
        {
            var input = player.GetComponent<PlayerInputHandler>();
            if (!input) return;
            Vector3 position = enemy.transform.position;
            float closest = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(position + Vector3.up, Vector3.down, 12f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= closest || hit.transform.IsChildOf(enemy.transform) || hit.normal.y < .45f) continue;
                closest = hit.distance;
                position.y = hit.point.y;
            }

            var bag = new GameObject(clothing ? "Recovered enemy kit" : "Recovered components");
            SceneManager.MoveGameObjectToScene(bag, enemy.gameObject.scene);
            bag.transform.position = position + Vector3.up * .15f;
            var pickup = bag.AddComponent<RecoveredEnemyGoods>();
            pickup.input = input;
            pickup.clothing = clothing;
            pickup.DrawBag();
            input.RegisterContextInteraction(pickup, bag.transform, "Search recovered kit", 2.7f, 60,
                () => !pickup.collected && FreeRoamEconomy.Instance, pickup.Collect, requiresFocus: false, useOnPress: true);
        }

        void DrawBag()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader) finish = new Material(shader) { color = new Color(.74f, .43f, .19f) };
            foreach (var size in new[] { new Vector3(.45f, .24f, .29f), new Vector3(.27f, .035f, .31f) })
            {
                var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
                piece.transform.SetParent(transform, false);
                piece.transform.localPosition = size.y < .1f ? Vector3.up * .10f : Vector3.zero;
                piece.transform.localScale = size;
                var shape = piece.GetComponent<Collider>();
                shape.enabled = false;
                Destroy(shape);
                if (finish) piece.GetComponent<MeshRenderer>().sharedMaterial = finish;
            }
        }

        void Collect()
        {
            var economy = FreeRoamEconomy.Instance;
            if (collected || !economy) return;
            collected = true;
            economy.CollectRecovered(clothing);
            Destroy(gameObject);
        }

        void OnGUI()
        {
            if (PhotoMode.IsActive || !input || !input.OwnsContextInteraction(this)) return;
            ReadableGameText.DrawNotice(input.BindingName(UnifiedControl.Interact, input.UsesGamepad)
                + " · Search recovered kit", .78f);
        }

        void OnDestroy()
        {
            if (finish) Destroy(finish);
        }
    }
}
