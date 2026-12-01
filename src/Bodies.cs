using UnityEngine;

namespace WildFauna
{
    /// <summary>
    /// Procedural anatomy per species (see <see cref="BodyPlan"/>). Sizes are in units of the rig's torso length
    /// (hip joint → neck base); proportions follow published measurements of the real animals.
    /// Station indices of the body sweep: 0 = rump point, 1 = hip, then the rig's spine bones, neck bone(s), head.
    ///   Hare rig : 1 Hips, 2 Spine, 3 Spine1, 4 Spine2, 5 Neck, 6 Head   (rest pose sits upright)
    ///   Wolf rig : 1 Pelvis, 2 Spine, 3 Spine1, 4 Spine2, 5 Neck, 6 Head
    ///   Deer rig : 1 Pelvis, 2 Spine, 3 Spine1, 4 Spine2, 5 Neck, 6 Neck1, 7 Head
    ///   Bjørn rig: 1 Hip, 2 Spine_01, 3 Spine_02, 4 Chest, 5 Neck, 6 Head
    /// Legs: 0 = top (inside the body), 1.. the rig's joints, last = toe tip. For legs W = half width, Up = front,
    /// Dn = back half depth.
    /// </summary>
    internal static class Bodies
    {
        private static Prof P(float at, float w, float up, float dn, float y = 0f, float sq = 2f) => new Prof(at, w, up, dn, y, sq);
        private static Prof R(float at, float r) => Prof.R(at, r);

        // ---------------------------------------------------------------- European rabbit (hare rig)
        internal static BodyPlan Rabbit(Sex sex)
        {
            var b = new BodyPlan
            {
                RumpExt = 0.2f, RumpDrop = 0.02f,
                Body = new[]
                {
                    P(0f, 0.12f, 0.12f, 0.1f), P(0.6f, 0.25f, 0.25f, 0.22f), P(1.3f, 0.29f, 0.29f, 0.29f), P(2.3f, 0.28f, 0.27f, 0.3f),
                    P(3.2f, 0.24f, 0.22f, 0.27f), P(4f, 0.19f, 0.18f, 0.22f), P(5f, 0.14f, 0.14f, 0.16f), P(6f, 0.12f, 0.12f, 0.12f),
                },
                HeadBack = 0.12f, HeadLen = 0.34f, HeadPitch = -12f,
                Head = new[]
                {
                    P(0f, 0.08f, 0.08f, 0.08f), P(0.22f, 0.15f, 0.15f, 0.13f), P(0.48f, 0.145f, 0.13f, 0.13f), P(0.72f, 0.115f, 0.1f, 0.105f),
                    P(0.9f, 0.08f, 0.07f, 0.075f), P(1f, 0.03f, 0.03f, 0.03f),
                },
                EyeT = 0.46f, EyeA = 22f, EyeSize = 0.036f,
                Ear = new[] { P(0f, 0.04f, 0.018f, 0.018f), P(0.3f, 0.07f, 0.016f, 0.016f), P(0.72f, 0.065f, 0.013f, 0.013f), P(1f, 0.012f, 0.008f, 0.008f) },
                EarT = 0.26f, EarA = 66f, EarLen = 0.38f, EarDir = new Vector3(0.25f, 1f, -0.18f), EarCup = 0.55f,
                // short cotton tail held up against the rump, raised further when fleeing (shows the white scut)
                Tail = new[] { R(0f, 0.05f), P(0.35f, 0.1f, 0.09f, 0.1f), P(0.75f, 0.085f, 0.08f, 0.08f), R(1f, 0.02f) },
                TailLen = 0.2f, TailBones = 2, TailCurve = new[] { new Vector2(0f, 0f), new Vector2(0.55f, 0.35f), new Vector2(0.85f, 0.75f) },
                TailRunLower = -25f,
                Front = new LegPlan
                {
                    TopExt = 0.04f, Paw = 0.12f, ToeY = 0.035f,
                    P = new[] { R(0f, 0.09f), P(1f, 0.1f, 0.12f, 0.1f), P(2f, 0.075f, 0.08f, 0.075f), P(3f, 0.05f, 0.05f, 0.05f), P(4f, 0.042f, 0.045f, 0.042f), R(5f, 0.03f) },
                },
                Hind = new LegPlan
                {
                    TopExt = 0.08f,
                    P = new[] { P(0f, 0.13f, 0.18f, 0.18f), P(1f, 0.13f, 0.2f, 0.19f), P(2f, 0.07f, 0.08f, 0.075f), P(3f, 0.055f, 0.05f, 0.05f), R(4f, 0.04f) },
                },
                Fluff = 0.05f,
            };
            b.Thicken(1.5f);   // tuned in rig units, see the unit note at the top
            if (sex == Sex.Young) return b.Young(1.2f, 1.05f, 0.95f);
            if (sex == Sex.Female) return b.Girth(0.98f);
            return b;
        }

        // ---------------------------------------------------------------- Eurasian red squirrel (hare rig, own tail bones)
        internal static BodyPlan Squirrel(Sex sex)
        {
            var b = new BodyPlan
            {
                RumpExt = 0.16f,
                Body = new[]
                {
                    P(0f, 0.09f, 0.09f, 0.08f), P(0.6f, 0.19f, 0.19f, 0.17f), P(1.3f, 0.21f, 0.21f, 0.21f), P(2.3f, 0.2f, 0.19f, 0.21f),
                    P(3.2f, 0.17f, 0.16f, 0.19f), P(4f, 0.14f, 0.13f, 0.16f), P(5f, 0.11f, 0.11f, 0.12f), P(6f, 0.1f, 0.1f, 0.1f),
                },
                HeadBack = 0.12f, HeadLen = 0.32f, HeadPitch = -14f,
                Head = new[]
                {
                    P(0f, 0.08f, 0.08f, 0.07f), P(0.22f, 0.15f, 0.15f, 0.13f), P(0.48f, 0.14f, 0.13f, 0.12f), P(0.72f, 0.1f, 0.09f, 0.09f),
                    P(0.9f, 0.065f, 0.06f, 0.06f), P(1f, 0.025f, 0.025f, 0.025f),
                },
                EyeT = 0.44f, EyeA = 24f, EyeSize = 0.042f,
                Ear = new[] { P(0f, 0.05f, 0.016f, 0.016f), P(0.45f, 0.055f, 0.014f, 0.014f), P(0.85f, 0.035f, 0.012f, 0.012f), P(1f, 0.01f, 0.008f, 0.008f) },
                EarT = 0.27f, EarA = 62f, EarLen = 0.17f, EarDir = new Vector3(0.25f, 1f, -0.15f), EarCup = 0.5f,
                // bushy plume: rises behind the back, the tip curls forward (lowered when running, see TailRig)
                Tail = new[] { R(0f, 0.05f), P(0.12f, 0.08f, 0.13f, 0.13f), P(0.35f, 0.1f, 0.2f, 0.2f), P(0.8f, 0.1f, 0.2f, 0.2f), P(0.95f, 0.07f, 0.12f, 0.12f), R(1f, 0.03f) },
                TailLen = 1.2f, TailBones = 5, TailRunLower = 65f,
                TailCurve = new[] { new Vector2(0f, 0f), new Vector2(0.25f, 0.12f), new Vector2(0.36f, 0.45f), new Vector2(0.3f, 0.82f), new Vector2(0.12f, 1.02f), new Vector2(-0.06f, 1.08f) },
                Front = new LegPlan
                {
                    TopExt = 0.04f, Paw = 0.1f, ToeY = 0.03f,
                    P = new[] { R(0f, 0.07f), P(1f, 0.075f, 0.09f, 0.08f), P(2f, 0.055f, 0.06f, 0.055f), P(3f, 0.038f, 0.04f, 0.038f), P(4f, 0.032f, 0.035f, 0.03f), R(5f, 0.022f) },
                },
                Hind = new LegPlan
                {
                    TopExt = 0.08f,
                    P = new[] { P(0f, 0.11f, 0.15f, 0.15f), P(1f, 0.11f, 0.16f, 0.15f), P(2f, 0.055f, 0.065f, 0.06f), P(3f, 0.042f, 0.04f, 0.04f), R(4f, 0.03f) },
                },
                Fluff = 0.05f,
            };
            b.Thicken(1.5f);   // tuned in rig units, see the unit note at the top
            // long ear tufts (the squirrel's trademark) and a wispy fringe on the plume
            b.Tufts.Add(new TuftPlan { On = PartKind.Ear, T0 = 0.65f, T1 = 1f, A0 = 30f, A1 = 150f, Count = 10, Len = 0.13f, Rad = 0.011f, Dir = new Vector3(0.1f, 1f, -0.1f), Normal = 0.2f, Jitter = 0.25f, Darken = 1f });
            b.Tufts.Add(new TuftPlan { On = PartKind.Tail, T0 = 0.12f, T1 = 0.99f, A0 = 0f, A1 = 360f, Count = 150, Len = 0.17f, Rad = 0.02f, Normal = 1.2f, Jitter = 0.4f });
            if (sex == Sex.Young) return b.Young(1.18f, 1.05f, 0.95f);
            return b;
        }

        // ---------------------------------------------------------------- red fox (wolf rig)
        internal static BodyPlan Fox(Sex sex)
        {
            var b = new BodyPlan
            {
                RumpExt = 0.14f,
                Body = new[]
                {
                    P(0f, 0.09f, 0.1f, 0.09f), P(0.6f, 0.16f, 0.16f, 0.18f, -0.03f), P(1f, 0.17f, 0.17f, 0.2f, -0.04f), P(2f, 0.15f, 0.15f, 0.19f, -0.05f),
                    P(3f, 0.17f, 0.16f, 0.25f, -0.07f), P(4f, 0.2f, 0.17f, 0.29f, -0.08f), P(4.6f, 0.19f, 0.16f, 0.25f, -0.06f), P(5f, 0.13f, 0.12f, 0.15f, -0.02f), P(6f, 0.1f, 0.1f, 0.1f),
                },
                HeadBack = 0.1f, HeadLen = 0.44f, HeadPitch = 4f,
                Head = new[]
                {
                    P(0f, 0.08f, 0.08f, 0.07f), P(0.2f, 0.17f, 0.14f, 0.12f), P(0.42f, 0.15f, 0.115f, 0.1f), P(0.62f, 0.08f, 0.075f, 0.07f),
                    P(0.84f, 0.05f, 0.05f, 0.045f), P(1f, 0.02f, 0.02f, 0.02f),
                },
                EyeT = 0.46f, EyeA = 32f, EyeSize = 0.024f,
                Ear = new[] { P(0f, 0.09f, 0.02f, 0.02f), P(0.45f, 0.065f, 0.017f, 0.017f), P(0.85f, 0.025f, 0.012f, 0.012f), P(1f, 0.004f, 0.006f, 0.006f) },
                EarT = 0.28f, EarA = 58f, EarLen = 0.3f, EarDir = new Vector3(0.28f, 1f, 0.05f), EarCup = 0.55f,
                Tail = new[] { R(0f, 0.07f), R(0.15f, 0.12f), R(0.5f, 0.17f), R(0.8f, 0.15f), R(0.95f, 0.09f), R(1f, 0.03f) },
                TailLen = 1.35f,
                Front = new LegPlan
                {
                    TopExt = 0.1f, Paw = 0.15f, ToeY = 0.03f,
                    P = new[] { P(0f, 0.07f, 0.1f, 0.09f), P(1f, 0.075f, 0.1f, 0.085f), P(2f, 0.05f, 0.055f, 0.055f), P(3f, 0.042f, 0.045f, 0.045f), P(4f, 0.032f, 0.035f, 0.028f) },
                },
                Hind = new LegPlan
                {
                    TopExt = 0.1f, Paw = 0.15f, ToeY = 0.03f,
                    P = new[] { P(0f, 0.12f, 0.17f, 0.17f), P(1f, 0.11f, 0.16f, 0.16f), P(2f, 0.065f, 0.075f, 0.075f), P(3f, 0.045f, 0.05f, 0.045f), P(4f, 0.042f, 0.045f, 0.04f), P(5f, 0.032f, 0.035f, 0.028f) },
                },
                Fluff = 0.04f,
            };
            b.Thicken(1.08f);   // tuned in rig units, see the unit note at the top
            b.Tufts.Add(new TuftPlan { On = PartKind.Tail, T0 = 0.08f, T1 = 0.98f, A0 = 0f, A1 = 360f, Count = 120, Len = 0.12f, Rad = 0.022f, Normal = 1.1f, Jitter = 0.35f });
            b.Tufts.Add(new TuftPlan { On = PartKind.Head, T0 = 0.22f, T1 = 0.42f, A0 = -60f, A1 = 20f, Count = 12, Len = 0.06f, Rad = 0.014f, Dir = new Vector3(1f, -0.3f, -0.4f), Normal = 0.6f });
            if (sex == Sex.Young) return b.Young(1.25f, 1.1f, 0.95f);
            if (sex == Sex.Female) return b.Girth(0.95f, 0.95f, 0.96f);
            return b;
        }

        // ---------------------------------------------------------------- arctic fox (wolf rig, winter coat)
        internal static BodyPlan ArcticFox(Sex sex)
        {
            var b = Fox(Sex.Male).Copy();
            b.Body = BodyPlan.Scale(b.Body, 1.3f);                      // dense winter fur, compact
            b.HeadLen = 0.36f;                                          // short muzzle
            b.Head = new[]
            {
                P(0f, 0.09f, 0.09f, 0.08f), P(0.22f, 0.19f, 0.15f, 0.13f), P(0.45f, 0.16f, 0.12f, 0.11f), P(0.66f, 0.09f, 0.08f, 0.08f),
                P(0.86f, 0.055f, 0.055f, 0.05f), P(1f, 0.022f, 0.022f, 0.022f),
            };
            b.Ear = new[] { P(0f, 0.07f, 0.02f, 0.02f), P(0.5f, 0.06f, 0.018f, 0.018f), P(0.85f, 0.035f, 0.014f, 0.014f), P(1f, 0.012f, 0.01f, 0.01f) };
            b.EarLen = 0.16f; b.EarA = 52f;                             // small rounded ears
            b.Tail = new[] { R(0f, 0.08f), R(0.15f, 0.15f), R(0.5f, 0.2f), R(0.8f, 0.18f), R(0.95f, 0.11f), R(1f, 0.04f) };
            b.TailLen = 1.1f;
            b.Front.P = BodyPlan.Scale(b.Front.P, 1.15f); b.Hind.P = BodyPlan.Scale(b.Hind.P, 1.12f);
            b.Fluff = 0.035f;
            // dense winter coat: a full ruff round neck and chest, fringes along the flanks, a very bushy tail
            b.Tufts = new System.Collections.Generic.List<TuftPlan>
            {
                new TuftPlan { On = PartKind.Body, T0 = 0.62f, T1 = 0.84f, A0 = 160f, A1 = 380f, Count = 60, Len = 0.1f, Rad = 0.024f, Normal = 1.1f, Dir = new Vector3(0f, -0.5f, -0.6f), Jitter = 0.35f },
                new TuftPlan { On = PartKind.Body, T0 = 0.12f, T1 = 0.6f, A0 = 190f, A1 = 350f, Count = 60, Len = 0.08f, Rad = 0.022f, Normal = 0.5f, Dir = new Vector3(0f, -1f, -0.5f) },
                new TuftPlan { On = PartKind.Tail, T0 = 0.08f, T1 = 0.98f, A0 = 0f, A1 = 360f, Count = 100, Len = 0.12f, Rad = 0.024f, Normal = 1f, Jitter = 0.35f },
                new TuftPlan { On = PartKind.Head, T0 = 0.15f, T1 = 0.4f, A0 = -60f, A1 = 20f, Count = 16, Len = 0.06f, Rad = 0.016f, Dir = new Vector3(1f, -0.3f, -0.4f), Normal = 0.6f },
            };
            if (sex == Sex.Young) return b.Young(1.22f, 1.1f, 0.95f);
            if (sex == Sex.Female) return b.Girth(0.95f);
            return b;
        }

        // ---------------------------------------------------------------- European badger (boar rig, short legs, own tail bones)
        // Researched: head-body 70-80 cm, shoulder 25-30 cm, up to 30 cm wide - a low, broad wedge widest at the hips
        // whose long coarse guard hairs hang over the short legs; short thick neck, small wedge-shaped head with a
        // blunt, broad-nosed snout, small ears, short tail, forefeet with 3-4 cm digging claws.
        internal static BodyPlan Badger(Sex sex)
        {
            var b = new BodyPlan
            {
                RumpExt = 0.2f, RumpDrop = -0.04f,
                // low wedge: widest at the hips, flat back, belly hanging low, narrowing to a short thick neck
                Body = new[]
                {
                    P(0f, 0.17f, 0.14f, 0.15f), P(0.6f, 0.37f, 0.25f, 0.3f, -0.02f, 2.4f), P(1f, 0.4f, 0.26f, 0.32f, -0.03f, 2.4f), P(2f, 0.39f, 0.25f, 0.33f, -0.03f, 2.4f),
                    P(3f, 0.34f, 0.23f, 0.32f, -0.03f, 2.3f), P(4f, 0.28f, 0.21f, 0.28f, -0.02f), P(5f, 0.2f, 0.17f, 0.19f), P(6f, 0.15f, 0.14f, 0.14f),
                },
                HeadBack = 0.08f, HeadLen = 0.36f, HeadPitch = 14f,
                // small wedge-shaped head, the snout ending in a broad flat nose pad
                Head = new[]
                {
                    P(0f, 0.11f, 0.1f, 0.1f), P(0.22f, 0.16f, 0.125f, 0.115f), P(0.45f, 0.13f, 0.1f, 0.095f), P(0.7f, 0.088f, 0.074f, 0.068f),
                    P(0.9f, 0.062f, 0.056f, 0.05f), P(1f, 0.045f, 0.04f, 0.036f, 0f, 2.6f),
                },
                EyeT = 0.5f, EyeA = 32f, EyeSize = 0.016f,
                Ear = new[] { P(0f, 0.05f, 0.018f, 0.018f), P(0.5f, 0.055f, 0.016f, 0.016f), P(1f, 0.015f, 0.012f, 0.012f) },
                EarT = 0.3f, EarA = 42f, EarLen = 0.085f, EarDir = new Vector3(0.7f, 1f, -0.25f), EarCup = 0.3f,
                // short tail held low and straight back
                Tail = new[] { R(0f, 0.06f), P(0.35f, 0.09f, 0.06f, 0.06f), P(0.8f, 0.07f, 0.05f, 0.05f), R(1f, 0.02f) },
                TailLen = 0.32f, TailBones = 2, TailRunLower = 0f,
                TailCurve = new[] { new Vector2(0f, 0f), new Vector2(0.6f, -0.05f), new Vector2(1f, -0.15f) },
                Front = new LegPlan
                {
                    TopExt = 0f, StartAt = 0.35f, Paw = 0.13f, ToeY = 0.018f,
                    // powerful forearm, broad forefoot with long claws reaching forward
                    P = new[] { P(0f, 0.11f, 0.12f, 0.12f), P(1f, 0.11f, 0.12f, 0.12f), P(2f, 0.1f, 0.1f, 0.1f), P(3f, 0.085f, 0.09f, 0.085f),
                                P(4f, 0.065f, 0.07f, 0.065f), P(5f, 0.07f, 0.06f, 0.05f, 0f, 2.6f), P(6f, 0.05f, 0.025f, 0.018f, 0f, 2.8f) },
                },
                Hind = new LegPlan
                {
                    TopExt = 0f, StartAt = 0.15f, Paw = 0.09f, ToeY = 0.018f,
                    P = new[] { P(0f, 0.15f, 0.19f, 0.19f), P(1f, 0.15f, 0.19f, 0.19f), P(2f, 0.11f, 0.12f, 0.12f), P(3f, 0.08f, 0.08f, 0.08f),
                                P(4f, 0.065f, 0.07f, 0.065f), P(5f, 0.068f, 0.055f, 0.045f, 0f, 2.6f), P(6f, 0.05f, 0.025f, 0.018f, 0f, 2.8f) },
                },
                Fluff = 0.05f,
            };
            // long coarse guard hairs: a fringe hanging from the flanks over the legs, and grizzled hair lying back on top
            b.Tufts.Add(new TuftPlan { On = PartKind.Body, T0 = 0.12f, T1 = 0.72f, A0 = 195f, A1 = 345f, Count = 110, Len = 0.1f, Rad = 0.022f, Normal = 0.35f, Dir = new Vector3(0f, -1f, -0.45f), Jitter = 0.25f });
            b.Tufts.Add(new TuftPlan { On = PartKind.Tail, T0 = 0.1f, T1 = 0.95f, A0 = 0f, A1 = 360f, Count = 24, Len = 0.07f, Rad = 0.018f, Normal = 0.8f, Dir = new Vector3(0f, -0.2f, -1f) });
            if (sex == Sex.Young) return b.Young(1.22f, 1.1f, 0.92f);
            if (sex == Sex.Female) return b.Girth(0.95f);
            return b;
        }

        // ---------------------------------------------------------------- brown bear (Bjørn rig)
        internal static BodyPlan BrownBear(Sex sex)
        {
            var b = new BodyPlan
            {
                RumpExt = 0.1f, RumpDrop = -0.02f,
                // muscular shoulder hump over the chest, rump a little lower
                Body = new[]
                {
                    P(0f, 0.12f, 0.12f, 0.11f), P(0.55f, 0.22f, 0.21f, 0.23f), P(1f, 0.25f, 0.23f, 0.26f), P(2f, 0.27f, 0.24f, 0.3f, -0.02f),
                    P(3f, 0.28f, 0.28f, 0.31f, -0.02f), P(4f, 0.27f, 0.34f, 0.3f), P(4.6f, 0.23f, 0.3f, 0.27f), P(5f, 0.17f, 0.2f, 0.21f), P(6f, 0.13f, 0.14f, 0.14f),
                },
                HeadBack = 0.08f, HeadLen = 0.33f, HeadPitch = 6f,
                // broad skull, dished face, medium muzzle
                Head = new[]
                {
                    P(0f, 0.08f, 0.08f, 0.08f), P(0.2f, 0.16f, 0.14f, 0.12f), P(0.42f, 0.15f, 0.12f, 0.11f), P(0.55f, 0.11f, 0.09f, 0.09f, -0.01f),
                    P(0.75f, 0.085f, 0.075f, 0.075f, -0.005f), P(0.92f, 0.065f, 0.06f, 0.055f), P(1f, 0.03f, 0.03f, 0.03f),
                },
                EyeT = 0.5f, EyeA = 26f, EyeSize = 0.013f,
                Ear = new[] { P(0f, 0.05f, 0.02f, 0.02f), P(0.5f, 0.055f, 0.02f, 0.02f), P(0.85f, 0.04f, 0.016f, 0.016f), P(1f, 0.012f, 0.012f, 0.012f) },
                EarT = 0.22f, EarA = 52f, EarLen = 0.07f, EarDir = new Vector3(0.5f, 1f, -0.05f), EarCup = 0.35f,
                Tail = new[] { R(0f, 0.04f), R(0.5f, 0.045f), R(1f, 0.015f) },
                TailLen = 0.06f,
                Front = new LegPlan
                {
                    TopExt = 0.05f,
                    P = new[] { P(0f, 0.12f, 0.14f, 0.14f), P(1f, 0.12f, 0.15f, 0.15f), P(2f, 0.1f, 0.12f, 0.11f), P(3f, 0.07f, 0.075f, 0.07f), P(4f, 0.07f, 0.07f, 0.065f), P(5f, 0.06f, 0.06f, 0.045f) },
                },
                Hind = new LegPlan
                {
                    TopExt = 0.05f,
                    P = new[] { P(0f, 0.13f, 0.16f, 0.16f), P(1f, 0.13f, 0.17f, 0.17f), P(2f, 0.1f, 0.12f, 0.12f), P(3f, 0.07f, 0.07f, 0.07f), P(4f, 0.065f, 0.07f, 0.065f), P(5f, 0.055f, 0.06f, 0.045f) },
                },
                Fluff = 0.06f,
            };
            // shaggy shoulders and cheeks
            b.Tufts.Add(new TuftPlan { On = PartKind.Body, T0 = 0.6f, T1 = 0.82f, A0 = 20f, A1 = 160f, Count = 50, Len = 0.05f, Rad = 0.018f, Normal = 1f, Dir = new Vector3(0f, -0.3f, -0.6f) });
            b.Tufts.Add(new TuftPlan { On = PartKind.Head, T0 = 0.15f, T1 = 0.4f, A0 = -50f, A1 = 30f, Count = 14, Len = 0.04f, Rad = 0.014f, Normal = 0.8f, Dir = new Vector3(1f, -0.4f, -0.5f) });
            if (sex == Sex.Young) return b.Young(1.25f, 1.15f, 0.92f);
            if (sex == Sex.Female) return b.Girth(0.92f, 0.92f, 0.94f);
            return b;
        }

        // ---------------------------------------------------------------- polar bear (Bjørn rig, long neck)
        internal static BodyPlan PolarBear(Sex sex)
        {
            var b = BrownBear(Sex.Male).Copy();
            // long body, no hump, hindquarters as high as the shoulders, long neck, small long head with a Roman nose
            b.Body = new[]
            {
                P(0f, 0.12f, 0.12f, 0.11f), P(0.55f, 0.21f, 0.22f, 0.22f), P(1f, 0.24f, 0.25f, 0.26f), P(2f, 0.25f, 0.24f, 0.29f, -0.02f),
                P(3f, 0.25f, 0.24f, 0.3f, -0.02f), P(4f, 0.23f, 0.25f, 0.28f), P(4.6f, 0.19f, 0.2f, 0.23f), P(5f, 0.14f, 0.15f, 0.17f), P(6f, 0.11f, 0.12f, 0.12f),
            };
            b.HeadLen = 0.37f; b.HeadPitch = 10f;
            b.Head = new[]
            {
                P(0f, 0.07f, 0.07f, 0.07f), P(0.2f, 0.13f, 0.12f, 0.1f), P(0.42f, 0.12f, 0.1f, 0.095f), P(0.62f, 0.09f, 0.085f, 0.08f, 0.005f),
                P(0.82f, 0.075f, 0.075f, 0.065f, 0.005f), P(0.94f, 0.06f, 0.055f, 0.05f), P(1f, 0.028f, 0.028f, 0.028f),
            };
            b.EarLen = 0.05f; b.EarT = 0.2f;
            b.Tufts = new System.Collections.Generic.List<TuftPlan>
            {
                new TuftPlan { On = PartKind.FrontLeg, T0 = 0.3f, T1 = 0.7f, A0 = 230f, A1 = 310f, Count = 12, Len = 0.05f, Rad = 0.018f, Normal = 1f },
            };
            if (sex == Sex.Young) return b.Young(1.25f, 1.15f, 0.92f);
            if (sex == Sex.Female) return b.Girth(0.92f, 0.92f, 0.94f);
            return b;
        }

        // ---------------------------------------------------------------- reindeer (deer rig)
        // Researched (wild Fennoscandian/Svalbard forms): shoulder 0.9-1.1 m, head-body 1.6-2.1 m, deep barrel-shaped
        // body on comparatively short, sturdy legs, rump rounding down behind the hips, short tail (10-20 cm, held
        // down), thick neck with a long pale mane under the throat, broad blunt hairy muzzle, small rounded ears,
        // big crescent hooves.
        internal static BodyPlan Reindeer(Sex sex)
        {
            var b = new BodyPlan
            {
                RumpExt = 0.24f, RumpDrop = -0.05f,
                Body = new[]
                {
                    P(0f, 0.12f, 0.11f, 0.16f, -0.07f), P(0.6f, 0.21f, 0.2f, 0.31f, -0.11f), P(1f, 0.23f, 0.22f, 0.35f, -0.12f), P(2f, 0.25f, 0.22f, 0.41f, -0.14f),
                    P(3f, 0.27f, 0.23f, 0.44f, -0.16f), P(4f, 0.26f, 0.25f, 0.45f, -0.15f), P(4.6f, 0.22f, 0.25f, 0.38f, -0.1f), P(5f, 0.16f, 0.19f, 0.27f, -0.05f),
                    P(6f, 0.13f, 0.14f, 0.18f), P(7f, 0.1f, 0.1f, 0.11f),
                },
                HeadBack = 0.08f, HeadLen = 0.44f,
                // broad, blunt, hairy muzzle
                Head = new[]
                {
                    P(0f, 0.075f, 0.075f, 0.075f), P(0.2f, 0.125f, 0.12f, 0.105f), P(0.45f, 0.1f, 0.09f, 0.095f), P(0.7f, 0.088f, 0.075f, 0.085f),
                    P(0.9f, 0.085f, 0.07f, 0.075f, 0f, 2.4f), P(1f, 0.05f, 0.045f, 0.045f),
                },
                EyeT = 0.4f, EyeA = 30f, EyeSize = 0.022f,
                Ear = new[] { P(0f, 0.045f, 0.018f, 0.018f), P(0.5f, 0.05f, 0.016f, 0.016f), P(0.85f, 0.035f, 0.012f, 0.012f), P(1f, 0.01f, 0.008f, 0.008f) },
                EarT = 0.26f, EarA = 40f, EarLen = 0.14f, EarDir = new Vector3(1f, 0.45f, -0.35f), EarCup = 0.45f, EarFacesOut = true,
                // short tail hanging against the rump (raised when alarmed and running)
                Tail = new[] { R(0f, 0.05f), P(0.35f, 0.065f, 0.045f, 0.05f), P(0.8f, 0.05f, 0.035f, 0.04f), R(1f, 0.018f) },
                TailLen = 0.17f, TailBones = 2, TailRunLower = -35f,
                TailCurve = new[] { new Vector2(0f, 0f), new Vector2(0.45f, -0.2f), new Vector2(0.65f, -0.85f) },
                Front = new LegPlan
                {
                    TopExt = 0f, StartAt = 0.3f, Paw = 0.05f, ToeY = 0.025f,
                    // stations: shoulder, shoulder joint, elbow, carpus, fetlock, hoof
                    P = new[] { P(0f, 0.12f, 0.15f, 0.15f), P(1f, 0.12f, 0.16f, 0.16f), P(2f, 0.1f, 0.13f, 0.12f), P(3f, 0.068f, 0.075f, 0.072f),
                                P(4f, 0.046f, 0.048f, 0.046f), P(5f, 0.05f, 0.052f, 0.05f), P(6f, 0.068f, 0.08f, 0.05f, 0f, 2.6f) },
                },
                Hind = new LegPlan
                {
                    TopExt = 0f, StartAt = 0.15f, Paw = 0.05f, ToeY = 0.025f,
                    // stations: hip, hip joint, stifle, hock, fetlock, hoof
                    P = new[] { P(0f, 0.13f, 0.2f, 0.2f), P(1f, 0.14f, 0.21f, 0.21f), P(2f, 0.11f, 0.14f, 0.15f), P(3f, 0.055f, 0.06f, 0.07f),
                                P(4f, 0.046f, 0.048f, 0.046f), P(5f, 0.05f, 0.052f, 0.05f), P(6f, 0.068f, 0.08f, 0.05f, 0f, 2.6f) },
                },
                Fluff = 0.04f,
            };
            // pale neck mane hanging under the throat
            b.Tufts.Add(new TuftPlan { On = PartKind.Body, T0 = 0.68f, T1 = 0.88f, A0 = 225f, A1 = 315f, Count = 55, Len = 0.2f, Rad = 0.024f, Dir = new Vector3(0f, -1f, 0.15f), Normal = 0.3f, Jitter = 0.2f });
            if (sex == Sex.Young) return b.Young(1.2f, 1.1f, 0.9f);
            if (sex == Sex.Female) return b.Girth(0.92f, 0.95f, 0.95f);
            return b;
        }

        // ---------------------------------------------------------------- Eurasian beaver (boar rig, short legs, own paddle tail)
        internal static BodyPlan Beaver(Sex sex)
        {
            var b = new BodyPlan
            {
                RumpExt = 0.2f, RumpDrop = -0.04f,
                // pear-shaped: broad, high hindquarters
                Body = new[]
                {
                    P(0f, 0.15f, 0.15f, 0.12f), P(0.6f, 0.32f, 0.3f, 0.29f), P(1f, 0.34f, 0.32f, 0.31f), P(2f, 0.33f, 0.3f, 0.32f),
                    P(3f, 0.3f, 0.27f, 0.3f), P(4f, 0.25f, 0.23f, 0.26f), P(5f, 0.17f, 0.16f, 0.17f), P(6f, 0.14f, 0.13f, 0.13f),
                },
                HeadBack = 0.1f, HeadLen = 0.3f,
                Head = new[]
                {
                    P(0f, 0.1f, 0.1f, 0.09f), P(0.25f, 0.15f, 0.13f, 0.12f), P(0.55f, 0.13f, 0.1f, 0.1f), P(0.8f, 0.1f, 0.08f, 0.08f),
                    P(0.95f, 0.07f, 0.06f, 0.06f), P(1f, 0.03f, 0.03f, 0.03f),
                },
                EyeT = 0.42f, EyeA = 34f, EyeSize = 0.018f,
                Ear = new[] { P(0f, 0.035f, 0.015f, 0.015f), P(0.5f, 0.035f, 0.014f, 0.014f), P(1f, 0.012f, 0.01f, 0.01f) },
                EarT = 0.24f, EarA = 50f, EarLen = 0.05f, EarDir = new Vector3(0.6f, 1f, -0.2f), EarCup = 0.2f,
                // flat, scaly paddle lying on the ground behind it
                Tail = new[] { P(0f, 0.06f, 0.05f, 0.05f), P(0.15f, 0.1f, 0.035f, 0.035f), P(0.4f, 0.16f, 0.03f, 0.03f, 0f, 3.5f), P(0.85f, 0.15f, 0.028f, 0.028f, 0f, 3.5f), P(1f, 0.06f, 0.02f, 0.02f) },
                TailLen = 0.75f, TailBones = 3, TailRunLower = 0f,
                TailCurve = new[] { new Vector2(0f, 0f), new Vector2(0.5f, -0.25f), new Vector2(1f, -0.3f) },
                Front = new LegPlan
                {
                    TopExt = 0.1f,
                    P = new[] { P(0f, 0.09f, 0.1f, 0.1f), P(1f, 0.08f, 0.09f, 0.09f), P(2f, 0.06f, 0.06f, 0.06f), P(3f, 0.045f, 0.045f, 0.045f), P(4f, 0.045f, 0.05f, 0.04f), P(5f, 0.04f, 0.05f, 0.03f) },
                },
                Hind = new LegPlan
                {
                    TopExt = 0.1f,
                    P = new[] { P(0f, 0.13f, 0.16f, 0.16f), P(1f, 0.12f, 0.15f, 0.15f), P(2f, 0.08f, 0.08f, 0.08f), P(3f, 0.06f, 0.06f, 0.06f), P(4f, 0.08f, 0.07f, 0.05f, 0f, 3f), P(5f, 0.09f, 0.08f, 0.03f, 0f, 3f) },
                },
                Fluff = 0.04f,
            };
            b.Thicken(1.27f);   // tuned in rig units, see the unit note at the top
            if (sex == Sex.Young) return b.Young(1.2f, 1.1f, 0.92f);
            return b;
        }
    }
}
