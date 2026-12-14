using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class MeridianClothingStore
    {
        static readonly int[] ShirtColors = { 0, 1, 2, 4, 10, 11 };
        static readonly int[] DenimColors = { 5, 6, 7 };
        static readonly int[] CoatColors = { 9, 3, 2, 7, 8, 11 };

        internal readonly struct DisplayPose
        {
            public readonly Vector3 Origin;
            public readonly float Yaw;
            public DisplayPose(Vector3 origin, float yaw) { Origin = origin; Yaw = yaw; }
            public Quaternion Rotation => Quaternion.Euler(0, Yaw, 0);
            public Vector3 Point(float x, float y, float z) => Origin + Rotation * At(x, y, z);
        }

        void WallDisplay(Batch batch, float x, float z, float width, float facing, int style, string heading)
        {
            var pose = new DisplayPose(At(x, 0, z), -facing);
            void Box(Material mat, float px, float py, float pz, float w, float h, float d)
            {
                batch.Box(mat, pose.Point(px, py, pz), At(w, h, d), pose.Rotation);
            }

            var low = pose.Point(0, .23f, -.34f);
            Solid(batch, "Wall merchandise base", oak, low, At(.71f, .43f, width));
            Box(plaster, 0, 1.43f, .03f, width, 2.64f, .13f);
            Box(walnut, 0, 2.70f, -.13f, width, .31f, .32f);
            Box(oak, 0, 2.26f, -.29f, width, .065f, .67f);
            Box(lamp, 0, 2.22f, -.53f, width - .22f, .018f, .027f);
            Box(charcoal, 0, 1.68f, -.41f, width - .29f, .028f, .028f);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(charcoal, side * (width * .5f - .11f), 1.45f, -.38f, .041f, 2.37f, .041f);
                Box(charcoal, side * (width * .5f - .12f), 1.68f, -.23f, .038f, .03f, .41f);
            }
            Text(heading, pose.Point(0, 2.70f, -.304f), 1.38f, Ivory, pose.Yaw, bold: true);

            for (int i = 0; i < 13; i++)
            {
                float across = (i - 6) * .195f;
                float yaw = pose.Yaw + (i == 0 || i == 12 ? 22f : 71f);
                var clothes = new DisplayPose(pose.Point(across, 1.68f, -.41f), yaw);
                Hang(batch, clothes, style, i / 2 + (int)(z / 4));
            }
            for (int i = 0; i < 5; i++)
            {
                var fold = new DisplayPose(pose.Point((i - 2) * .49f, .456f, -.34f), pose.Yaw);
                FoldStack(batch, fold, style == 2 ? DenimColors[i % DenimColors.Length] : ShirtColors[i], 3 + i % 2);
                batch.Box(paper, pose.Point((i - 2) * .49f, .375f, -.70f), At(.13f, .039f, .009f), pose.Rotation);
            }
            for (int i = 0; i < 4; i++)
                FoldStack(batch, new DisplayPose(pose.Point((i - 1.5f) * .59f, 2.30f, -.31f), pose.Yaw),
                    ShirtColors[(i + style) % ShirtColors.Length], 2 + i % 2);
        }

        void FloorRack(Batch batch, float x, float z, float yaw, int style, string heading, string price)
        {
            const float length = 2.52f;
            var rack = new DisplayPose(At(x, 0, z), yaw);
            batch.Box(oak, At(x, .054f, z), At(.82f, .095f, length + .13f));
            Child("Freestanding clothing rack", At(x, .83f, z)).AddComponent<BoxCollider>().size =
                At(.76f, 1.64f, length + .07f);
            for (int side = -1; side <= 1; side += 2)
            {
                batch.Box(charcoal, rack.Point(side * 1.21f, .87f, 0), At(.035f, 1.57f, .035f), rack.Rotation);
                batch.Box(charcoal, rack.Point(side * 1.21f, .137f, 0), At(.045f, .043f, .71f), rack.Rotation);
            }
            batch.Box(charcoal, rack.Point(0, 1.64f, 0), At(length, .03f, .035f), rack.Rotation);
            for (int i = 0; i < 14; i++)
            {
                float yawOffset = i == 13 ? 42f : 76f + i % 3 * 4f;
                Hang(batch, new DisplayPose(rack.Point((i - 6.5f) * .166f, 1.64f, 0), yaw + yawOffset),
                    style, i / 2);
            }
            batch.Box(charcoal, At(x, 1.82f, z - 1.16f), At(.023f, .34f, .022f));
            batch.Box(walnut, At(x, 1.99f, z - 1.16f), At(.76f, .29f, .038f));
            Text(heading, At(x, 2.043f, z - 1.183f), .68f, Ivory, bold: true);
            Text(price, At(x, 1.932f, z - 1.183f), .91f, Ivory);
        }

        void FoldTable(Batch batch, float x, float z, int palette)
        {
            Solid(batch, "Folded clothing display", oak, At(x, .77f, z), At(1.62f, .12f, 2.17f));
            for (int side = -1; side <= 1; side += 2)
            for (int end = -1; end <= 1; end += 2)
                batch.Box(charcoal, At(x + side * .70f, .40f, z + end * .96f), At(.043f, .72f, .043f));
            batch.Box(walnut, At(x, .26f, z), At(1.43f, .07f, 1.95f));
            for (int row = 0; row < 3; row++)
            for (int col = 0; col < 2; col++)
            {
                var pose = new DisplayPose(At(x + (col - .5f) * .62f, .837f, z + (row - 1) * .60f), (col - row) * 3);
                FoldStack(batch, pose, (row * 2 + col + palette) % fabrics.Length, 3 + (row + col) % 3);
                batch.Box(paper, At(pose.Origin.x, .849f, pose.Origin.z - .235f), At(.12f, .027f, .043f));
                if (row < 2)
                    FoldStack(batch, new DisplayPose(At(pose.Origin.x, .30f, pose.Origin.z + .16f), 0),
                        DenimColors[(row + col) % DenimColors.Length], 2 + row);
            }
        }

        void Checkout(Batch batch)
        {
            const float x = -3.48f, z = 11.88f;
            Solid(batch, "Checkout millwork", walnut, At(x, .52f, z), At(3.43f, 1.01f, .87f));
            batch.Box(oak, At(x, 1.05f, z), At(3.55f, .095f, 1.00f));
            batch.Box(charcoal, At(x, .10f, z), At(3.50f, .12f, .88f));
            for (int i = 0; i < 56; i++)
                batch.Box(oak, At(x - 1.65f + i * .06f, .53f, z - .453f), At(.025f, .81f, .038f));
            batch.Box(brass, At(x, .94f, z - .48f), At(3.44f, .024f, .025f));
            batch.Box(charcoal, At(x - .88f, 1.16f, z + .15f), At(.43f, .11f, .31f));
            batch.Box(charcoal, At(x - .88f, 1.30f, z + .19f), At(.057f, .24f, .058f));
            batch.Box(charcoal, At(x - .88f, 1.48f, z + .19f), At(.55f, .33f, .085f), Quaternion.Euler(12, 0, 0));
            batch.Box(screen, At(x - .88f, 1.48f, z + .238f), At(.48f, .266f, .011f), Quaternion.Euler(12, 0, 0));
            Text("CUT & WEAVE", At(x - .88f, 1.484f, z + .255f), .34f, Ink, 180f, true);
            batch.Box(charcoal, At(x - .33f, 1.142f, z - .27f), At(.135f, .077f, .207f), Quaternion.Euler(-14, 0, 0));
            batch.Box(screen, At(x - .33f, 1.183f, z - .255f), At(.105f, .012f, .081f), Quaternion.Euler(-14, 0, 0));
            for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                batch.Box(paper, At(x - .369f + i * .039f, 1.181f - j * .006f, z - .30f - j * .019f), At(.021f, .007f, .011f));
            FoldStack(batch, new DisplayPose(At(x + .40f, 1.10f, z - .135f), -12), 1, 3);
            for (int i = 0; i < 2; i++)
                Bag(batch, new DisplayPose(At(x + 1.04f + .27f * i, 1.10f, z + .12f), 7 + i * 18));
            batch.Box(walnut, At(x, 2.18f, 13.11f), At(4.05f, .90f, .12f));
            batch.Box(lamp, At(x, 1.71f, 13.00f), At(3.80f, .018f, .035f));
            Text("CHECKOUT", At(x, 2.24f, 13.04f), 2.7f, Ivory, bold: true);
            Text("CUT & WEAVE", At(x, 1.95f, 13.04f), 1.0f, Ivory);
        }

        void Bag(Batch batch, DisplayPose pose)
        {
            var rotation = pose.Rotation;
            batch.Box(paper, pose.Point(0, .173f, 0), At(.253f, .34f, .129f), rotation);
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * .056f;
                var last = pose.Point(-.067f, .33f, z);
                for (int i = 1; i <= 8; i++)
                {
                    float a = Mathf.PI * i / 8;
                    var end = pose.Point(-Mathf.Cos(a) * .067f, .33f + Mathf.Sin(a) * .091f, z);
                    batch.Tube(walnut, last, end, .009f, .009f, .009f, .009f, 6);
                    last = end;
                }
            }
            batch.Box(walnut, pose.Point(0, .169f, -.066f), At(.095f, .047f, .007f), rotation);
        }

        void Window(Batch batch, float x, float z, float yaw, int top, int denim)
        {
            Solid(batch, "Window display plinth", walnut, At(x, .21f, z), At(2.40f, .37f, 1.27f));
            batch.Box(oak, At(x, .41f, z), At(2.40f, .063f, 1.27f));
            batch.Box(brass, At(x, .43f, z - .636f), At(2.33f, .022f, .025f));
            var model = new DisplayPose(At(x, .445f, z), yaw);
            batch.Box(charcoal, model.Point(0, .017f, 0), At(.64f, .03f, .48f), model.Rotation);
            for (int side = -1; side <= 1; side += 2)
            {
                batch.Box(fabrics[0], model.Point(side * .10f, .057f, -.073f), At(.144f, .070f, .30f), model.Rotation);
                batch.Box(charcoal, model.Point(side * .10f, .121f, -.051f), At(.13f, .09f, .25f), model.Rotation);
            }
            Jeans(batch, new DisplayPose(model.Point(0, .96f, 0), yaw), fabrics[denim]);
            Top(batch, new DisplayPose(model.Point(0, 1.57f, 0), yaw), fabrics[top], x < 0 ? 3 : 1);
            batch.Tube(plaster, model.Point(0, 1.53f, 0), model.Point(0, 1.68f, -.004f), .059f, .052f, .053f, .048f);
            batch.Profile(plaster, model, new[]
            {
                At(1.635f,.043f,.053f), At(1.67f,.073f,.074f), At(1.77f,.078f,.091f),
                At(1.85f,.060f,.061f), At(1.875f,.020f,.026f), At(1.88f,.002f,.002f),
            });
            FoldStack(batch, new DisplayPose(model.Point(.71f, .009f, .027f), yaw + 11), x < 0 ? 10 : 9, 3);
            batch.Box(walnut, At(x, .257f, z - .64f), At(.98f, .20f, .022f));
            Text(x < 0 ? "FIELD LAYERS" : "OFF-DUTY DENIM", At(x, .262f, z - .658f), .80f, Ivory, bold: true);
        }

        void Hang(Batch batch, DisplayPose pose, int style, int colorIndex)
        {
            var previous = pose.Point(0, -.076f, -.002f);
            for (int p = 0; p <= 6; p++)
            {
                float angle = -.50f + p * .57f;
                var next = pose.Point(0, Mathf.Sin(angle) * .041f, Mathf.Cos(angle) * -.036f);
                batch.Tube(charcoal, previous, next, .005f, .005f, .005f, .005f, 5);
                previous = next;
            }
            for (int arm = -1; arm <= 1; arm += 2)
                batch.Tube(oak, pose.Point(0, -.081f, 0), pose.Point(arm * .205f, -.172f, 0), .021f, .014f, .016f, .013f, 7);
            var drape = new DisplayPose(pose.Point(0, -.105f, 0), pose.Yaw);
            if (style == 2)
            {
                batch.Tube(oak, pose.Point(-.17f, -.175f, 0), pose.Point(.17f, -.175f, 0), .009f, .01f, .009f, .01f, 5);
                Jeans(batch, new DisplayPose(drape.Point(0, -.076f, 0), pose.Yaw), fabrics[DenimColors[colorIndex % DenimColors.Length]]);
                return;
            }
            int[] palette = style == 3 ? CoatColors : ShirtColors;
            Top(batch, drape, fabrics[palette[colorIndex % palette.Length]], style);
        }

        void Top(Batch batch, DisplayPose pose, Material mat, int style)
        {
            bool jacket = style == 3;
            bool longSleeve = style != 0;
            float hem = jacket ? -.67f : -.59f;
            float padding = jacket ? .029f : 0f;
            batch.Profile(mat, pose, new[]
            {
                At(hem,.168f,.072f+padding), At(hem+.027f,.181f,.082f+padding),
                At(-.46f,.171f,.084f+padding), At(-.34f,.170f,.090f+padding), At(-.24f,.186f,.099f+padding),
                At(-.129f,.214f,.100f+padding), At(-.075f,.192f,.089f+padding),
                At(-.038f,.125f,.066f+padding), At(-.012f,.070f,.049f), At(-.031f,.058f,.042f),
            }, ripple: .0044f);
            for (int side = -1; side <= 1; side += 2)
            {
                var shoulder = pose.Point(side * .174f, -.113f, 0);
                var upper = pose.Point(side * (longSleeve ? .242f : .284f), longSleeve ? -.32f : -.251f, 0);
                var cuff = pose.Point(side * (longSleeve ? .264f : .297f), longSleeve ? hem + .033f : -.278f, -.014f);
                batch.Tube(mat, shoulder, upper, .086f + padding, .086f + padding, .066f, .067f + padding);
                batch.Tube(mat, upper, cuff, .066f, .067f + padding, .052f, .051f + padding);
                batch.Tube(mat, Vector3.Lerp(upper, cuff, .85f), cuff, .055f, .055f + padding, .055f, .056f + padding);
            }

            if (jacket)
            {
                batch.Box(charcoal, pose.Point(0, -.349f, -.123f), At(.013f, .572f, .017f), pose.Rotation);
                batch.Box(brass, pose.Point(0, -.138f, -.138f), At(.018f, .038f, .016f), pose.Rotation);
                for (int side = -1; side <= 1; side += 2)
                {
                    var angle = pose.Rotation * Quaternion.Euler(0, 0, -side * 21);
                    batch.Box(charcoal, pose.Point(side * .107f, -.476f, -.115f), At(.012f, .13f, .012f), angle);
                    batch.Box(mat, pose.Point(side * .037f, -.051f, -.051f), At(.068f, .107f, .033f), angle);
                }
            }
            else
            {
                batch.Box(mat, pose.Point(-.092f, -.256f, -.095f), At(.082f, .086f, .012f),
                    pose.Rotation * Quaternion.Euler(-3, -15, 0));
            }
            batch.Box(paper, pose.Point(.09f, -.108f, -.108f - padding), At(.025f, .040f, .010f), pose.Rotation);
        }

        void Jeans(Batch batch, DisplayPose pose, Material mat)
        {
            batch.Profile(mat, pose, new[]
            {
                At(-.263f,.145f,.070f), At(-.184f,.184f,.094f), At(-.102f,.179f,.096f),
                At(-.019f,.161f,.078f), At(0,.162f,.079f),
            }, ripple: .003f);
            for (int side = -1; side <= 1; side += 2)
            {
                var leg = new DisplayPose(pose.Point(side * .099f, 0, .004f), pose.Yaw);
                batch.Profile(mat, leg, new[]
                {
                    At(-.808f,.068f,.047f), At(-.773f,.070f,.050f), At(-.57f,.070f,.053f),
                    At(-.44f,.075f,.059f), At(-.32f,.082f,.067f), At(-.18f,.095f,.073f),
                }, ripple: .004f);
                batch.Box(mat, leg.Point(0, -.789f, 0), At(.138f, .024f, .095f), pose.Rotation);
                batch.Box(mat, pose.Point(side * .115f, -.018f, -.071f), At(.023f, .057f, .015f), pose.Rotation);
            }
            batch.Box(brass, pose.Point(0, -.027f, -.082f), At(.018f, .017f, .012f), pose.Rotation);
            batch.Box(paper, pose.Point(.122f, -.072f, -.084f), At(.054f, .033f, .012f), pose.Rotation);
        }

        void FoldStack(Batch batch, DisplayPose pose, int fabric, int quantity)
        {
            var mat = fabrics[fabric];
            for (int layer = 0; layer < quantity; layer++)
            {
                float wobble = (layer % 3 - 1) * .009f;
                var item = new DisplayPose(pose.Point(wobble, layer * .044f, -wobble), pose.Yaw + (layer % 2) * 3);
                batch.Profile(mat, item, new[]
                {
                    At(0,.14f,.168f), At(.009f,.165f,.185f), At(.034f,.164f,.184f), At(.043f,.144f,.165f),
                }, sides: 16, squareness: .36f, ripple: .003f);
            }
            batch.Box(paper, pose.Point(.049f, quantity * .044f, -.083f), At(.095f, .004f, .045f), pose.Rotation);
        }
    }
}
