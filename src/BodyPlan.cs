using System.Collections.Generic;
using UnityEngine;

namespace WildFauna
{
    /// <summary>
    /// Cross-section key of a swept body part. <see cref="At"/> is the station: a chain index for chains built from
    /// bones (body: 0 = rump point, 1 = hip, 2.. the spine/neck bones, last = head joint; legs: 0 = top, 1.. joints)
    /// or 0..1 for head, ears and tail. All sizes are in units of the rig's torso length (hip → neck base).
    /// W = half width, Up/Dn = half height above/below the centre line, Y = shift of the centre along the dorsal
    /// (legs: cranial) axis, Sq = superellipse exponent (2 = ellipse, higher = boxier, lower = diamond).
    /// </summary>
    internal struct Prof
    {
        public float At, W, Up, Dn, Y, Sq;
        public Prof(float at, float w, float up, float dn, float y = 0f, float sq = 2f) { At = at; W = w; Up = up; Dn = dn; Y = y; Sq = sq; }
        public static Prof R(float at, float r, float y = 0f) => new Prof(at, r, r, r, y);
        public Prof Scaled(float f) => new Prof(At, W * f, Up * f, Dn * f, Y * f, Sq);
    }

    internal class LegPlan
    {
        public Prof[] P;
        /// <summary>Extension of the leg above its first joint, into the body (units).</summary>
        public float TopExt = 0.12f;
        /// <summary>Start the leg this far down its first segment (0..1) instead of at the first joint (shoulder blade
        /// or hip joint sitting above the back line).</summary>
        public float StartAt;
        /// <summary>Paw/foot extension forward from the last joint (units, 0 = none), its tip height above ground.</summary>
        public float Paw, ToeY = 0.02f;
        public LegPlan Copy() => (LegPlan)MemberwiseClone();
    }

    /// <summary>Fine hair strands growing out of a part (manes, ear tufts, fluffy tail fringes, cheek ruffs).</summary>
    internal class TuftPlan
    {
        public PartKind On;
        public float T0, T1;               // range along the part (0..1)
        public float A0, A1;               // angle range in degrees (0 = right, 90 = top/front, 180 = left, 270 = bottom)
        public int Count;
        public float Len, Rad;             // units
        /// <summary>Growth direction in the body frame (x right, y up, z forward); zero = along the surface normal.</summary>
        public Vector3 Dir;
        public float Normal = 0.5f;        // how much of the surface normal is mixed into Dir
        public float Jitter = 0.3f;
        public float Darken;               // 0..1 towards the coat's Dark colour
    }

    internal enum PartKind { Body, Head, Ear, FrontLeg, HindLeg, Tail, Eye, Extra }

    /// <summary>Procedural anatomy of one species/sex (see <see cref="BodyBuilder"/>).</summary>
    internal class BodyPlan
    {
        public float RumpExt = 0.14f, RumpDrop;
        public Prof[] Body;

        // head: separate sweep from behind the head joint (occiput) to the nose tip, along the head bone's snout axis
        public Prof[] Head;
        public float HeadBack = 0.1f, HeadLen = 0.45f;
        public float HeadPitch;            // degrees, + = snout tilted further down
        public Vector3 HeadShift;          // units in the head frame (x right, y up, z snout)
        public bool Jaw = true;            // lower head follows the jaw bone (open mouth)

        // ears: on the head surface at (EarT, EarA), direction in the head frame (x out, y up, z snout)
        public Prof[] Ear;
        public float EarT = 0.3f, EarA = 55f, EarLen = 0.15f, EarCup = 0.45f;
        public Vector3 EarDir = new Vector3(0.35f, 1f, -0.25f);
        public bool EarFacesOut;           // opening faces sideways (moose, rabbit laid back) instead of forward

        // eyes
        public float EyeT = 0.45f, EyeA = 28f, EyeSize = 0.03f;

        // tail: along the rig's tail bones, or along own bones (TailBones > 0) laid out on TailCurve
        public Prof[] Tail;
        public float TailLen;
        public int TailBones;
        public Vector2[] TailCurve;        // (back, up) control points, unit = TailLen
        public float TailRunLower = 60f;   // own bones: degrees the tail is lowered when running

        public LegPlan Front, Hind;
        public float Fluff = 0.04f;        // lumpy fur silhouette (fraction of the radius)
        // continuous skin: how far (units) legs, head and tail blend into the trunk; grid spacing factor
        public float LegBlend = 0.08f, HeadBlend = 0.05f, TailBlend = 0.035f, CellScale = 1f;
        /// <summary>Legs are cut this high (units) above the trunk's centre line.</summary>
        public float LegTop;
        /// <summary>Vertex budget of the skin (it is generated finer and then simplified).</summary>
        public int SkinVerts = 3800;
        public List<TuftPlan> Tufts = new List<TuftPlan>();
        /// <summary>Extra blobs (moose bell, bear hump) in the body frame: position relative to a bone, sizes in units.</summary>
        public List<ExtraPlan> Extras = new List<ExtraPlan>();

        public BodyPlan Copy()
        {
            var b = (BodyPlan)MemberwiseClone();
            b.Body = (Prof[])Body?.Clone(); b.Head = (Prof[])Head?.Clone(); b.Ear = (Prof[])Ear?.Clone(); b.Tail = (Prof[])Tail?.Clone();
            b.Front = Front?.Copy(); b.Hind = Hind?.Copy();
            b.Tufts = new List<TuftPlan>(Tufts); b.Extras = new List<ExtraPlan>(Extras);
            return b;
        }

        /// <summary>Young animals: big head and ears, slimmer body.</summary>
        public BodyPlan Young(float head = 1.22f, float ears = 1.12f, float body = 0.92f)
        {
            var b = Copy();
            b.Head = Scale(b.Head, head); b.HeadLen *= head; b.HeadBack *= head; b.EyeSize *= head * 1.1f;
            b.Ear = Scale(b.Ear, ears); b.EarLen *= ears;
            b.Body = Scale(b.Body, body);
            b.Tufts = b.Tufts.FindAll(t => t.On == PartKind.Ear || t.On == PartKind.Tail);
            b.Extras = new List<ExtraPlan>();
            return b;
        }

        /// <summary>Slimmer/stockier variant (females): body and legs scaled in thickness.</summary>
        public BodyPlan Girth(float body, float legs = 1f, float head = 1f)
        {
            var b = Copy();
            b.Body = Scale(b.Body, body);
            if (b.Front != null) b.Front.P = Scale(b.Front.P, legs);
            if (b.Hind != null) b.Hind.P = Scale(b.Hind.P, legs);
            b.Head = Scale(b.Head, head);
            return b;
        }

        /// <summary>All cross-sections thicker/thinner by <paramref name="f"/> (lengths unchanged).</summary>
        public BodyPlan Thicken(float f)
        {
            Body = Scale(Body, f); Head = Scale(Head, f); Ear = Scale(Ear, f); Tail = Scale(Tail, f);
            if (Front != null) { Front = Front.Copy(); Front.P = Scale(Front.P, f); }
            if (Hind != null) { Hind = Hind.Copy(); Hind.P = Scale(Hind.P, f); }
            return this;
        }

        internal static Prof[] Scale(Prof[] p, float f)
        {
            if (p == null) return null;
            var r = new Prof[p.Length];
            for (int i = 0; i < p.Length; i++) { r[i] = p[i]; r[i].W *= f; r[i].Up *= f; r[i].Dn *= f; r[i].Y *= f; }
            return r;
        }
    }

    internal class ExtraPlan
    {
        public string Bone;                // rig role: "head", "neck", "chest", "hip"
        public Vector3 Pos;                // offset in the body frame (units) from that bone
        public Vector3 Dir = Vector3.down; // sweep direction (body frame)
        public float Len;
        public Prof[] P;                   // 0..1 along
        public float Darken;
    }

    /// <summary>Which vanilla bones play which anatomical role.</summary>
    internal class RigMap
    {
        public string[] Body;              // hip, spine bones, neck bones, head (rump point is added in front)
        public string Head, Jaw;
        public Vector3 Snout;              // head bone local axis along the snout
        public string[] EarL, EarR;        // 1-2 bones each, used for skinning
        public string[] Tail;
        public string[] FrontL, FrontR, HindL, HindR;
        public string Chest;               // shoulder region (front legs blend into it)

        internal static readonly Dictionary<string, RigMap> All = new Dictionary<string, RigMap>
        {
            ["Wolf"] = new RigMap
            {
                // ears follow the head: the wolf's ear bones are driven by its cloth simulation and drift off the skull
                Body = new[] { "Pelvis", "Spine", "Spine1", "Spine2", "Neck", "Head" }, Head = "Head", Jaw = "Jaw", Snout = Vector3.up,
                EarL = null, EarR = null, Tail = new[] { "Tail", "Tail1", "Tail2", "Tail3" },
                FrontL = new[] { "L UpperArm", "L Forearm", "L Hand" }, FrontR = new[] { "R UpperArm", "R Forearm", "R Hand" },
                HindL = new[] { "L Thigh", "L Calf", "L HorseLink", "L Foot" }, HindR = new[] { "R Thigh", "R Calf", "R HorseLink", "R Foot" },
                Chest = "Spine2",
            },
            ["Deer"] = new RigMap
            {
                Body = new[] { "Pelvis", "Spine", "Spine1", "Spine2", "Neck", "Neck1", "Head" }, Head = "Head", Jaw = "Jaw", Snout = Vector3.up,
                EarL = new[] { "L Ear" }, EarR = new[] { "R Ear" }, Tail = new[] { "Tail", "Tail_end" },
                FrontL = new[] { "L Clavicle", "L UpperArm", "L Forearm", "L Hand", "L Finger0" }, FrontR = new[] { "R Clavicle", "R UpperArm", "R Forearm", "R Hand", "R Finger0" },
                HindL = new[] { "L Thigh", "L Calf", "L HorseLink", "L Foot", "L Toe0" }, HindR = new[] { "R Thigh", "R Calf", "R HorseLink", "R Foot", "R Toe0" },
                Chest = "Spine2",
            },
            ["Hare"] = new RigMap
            {
                Body = new[] { "Hips", "Spine", "Spine1", "Spine2", "Neck", "Head" }, Head = "Head", Jaw = null, Snout = Vector3.back,
                EarL = new[] { "Ear.l", "ear1.l" }, EarR = new[] { "Ear.r", "ear1.r" }, Tail = new[] { "Tail" },
                FrontL = new[] { "Shoulder.l", "FrontUpperLeg.l", "FrontLowerLeg.l", "FrontFoot.l" }, FrontR = new[] { "Shoulder.r", "FrontUpperLeg.r", "FrontLowerLeg.r", "FrontFoot.r" },
                HindL = new[] { "BackUpperLeg.l", "BackLowerLeg.l", "BackFoot.l", "BackToe.l" }, HindR = new[] { "BackUpperLeg.r", "BackLowerLeg.r", "BackFoot.r", "BackToe.r" },
                Chest = "Spine2",
            },
            ["Bjorn"] = new RigMap
            {
                Body = new[] { "Hip", "Spine_01", "Spine_02", "Chest", "Neck", "Head" }, Head = "Head", Jaw = "Jaw", Snout = Vector3.up,
                EarL = new[] { "Ear.L" }, EarR = new[] { "Ear.R" }, Tail = new[] { "Tail" },
                FrontL = new[] { "Shoulder.L", "Front_UpperLeg.L", "Front_LowerLeg.L", "Front_Foot.L", "Front_Toe.L" },
                FrontR = new[] { "Shoulder.R", "Front_UpperLeg.R", "Front_LowerLeg.R", "Front_Foot.R", "Front_Toe.R" },
                HindL = new[] { "Pelvis.L", "Back_UpperLeg.L", "Back_LowerLeg.L", "Back_Foot.L", "Back_Toe.L" },
                HindR = new[] { "Pelvis.R", "Back_UpperLeg.R", "Back_LowerLeg.R", "Back_Foot.R", "Back_Toe.R" },
                Chest = "Chest",
            },
            ["Boar"] = new RigMap
            {
                Body = new[] { "Pelvis", "Spine", "Spine1", "Spine2", "Neck", "Head" }, Head = "Head", Jaw = "Jaw", Snout = Vector3.up,
                EarL = new[] { "L Ear" }, EarR = new[] { "R Ear" }, Tail = new[] { "Tail01", "Tail02", "Tail03" },
                FrontL = new[] { "L Clavicle", "L UpperArm", "L Forearm", "L Hand", "L Finger0" }, FrontR = new[] { "R Clavicle", "R UpperArm", "R Forearm", "R Hand", "R Finger0" },
                HindL = new[] { "L Thigh", "L Calf", "L HorseLink", "L Foot", "L Toe0" }, HindR = new[] { "R Thigh", "R Calf", "R HorseLink", "R Foot", "R Toe0" },
                Chest = "Spine2",
            },
        };
    }
}
