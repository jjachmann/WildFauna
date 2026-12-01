// Minimal scene graph / asset stand-ins for the preview (see UnityMath.cs).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace UnityEngine
{
    public class Object
    {
        public string name = "";
        public static void Destroy(Object o) { if (o is Component c) c.gameObject.Components.Remove(c); }
        public static void DestroyImmediate(Object o) => Destroy(o);
        public static T Instantiate<T>(T o) where T : Object => o;
        public static implicit operator bool(Object o) => o != null;
        public int GetInstanceID() => GetHashCode();
    }

    public class SerializeField : Attribute { }
    public class HideInInspector : Attribute { }

    public class GameObject : Object
    {
        internal readonly List<Component> Components = new List<Component>();
        public Transform transform { get; }
        public int layer;
        public bool activeSelf { get; private set; } = true;
        public GameObject(string name = "GameObject") { this.name = name; transform = new Transform(); transform.Attach(this); Components.Add(transform); }
        public void SetActive(bool v) => activeSelf = v;
        public bool activeInHierarchy => activeSelf && (transform.parent == null || transform.parent.gameObject.activeInHierarchy);
        public T AddComponent<T>() where T : Component, new() { var c = new T(); c.Attach(this); Components.Add(c); c.OnAdded(); return c; }
        public T GetComponent<T>() where T : class => Components.OfType<T>().FirstOrDefault();
        public T[] GetComponents<T>() where T : class => Components.OfType<T>().ToArray();
        public T GetComponentInChildren<T>(bool inactive = false) where T : class => GetComponentsInChildren<T>(inactive).FirstOrDefault();
        public T[] GetComponentsInChildren<T>(bool inactive = false) where T : class => transform.GetComponentsInChildren<T>(inactive);
    }

    public class Component : Object
    {
        public GameObject gameObject { get; private set; }
        internal void Attach(GameObject g) { gameObject = g; name = g.name; }
        internal virtual void OnAdded() { }
        public Transform transform => gameObject.transform;
        public T GetComponent<T>() where T : class => gameObject.GetComponent<T>();
        public T GetComponentInChildren<T>(bool inactive = false) where T : class => gameObject.GetComponentInChildren<T>(inactive);
        public T[] GetComponentsInChildren<T>(bool inactive = false) where T : class => gameObject.GetComponentsInChildren<T>(inactive);
        public T GetComponentInParent<T>() where T : class
        {
            for (var t = transform; t != null; t = t.parent) { var c = t.gameObject.GetComponent<T>(); if (c != null) return c; }
            return null;
        }
        public string tag = "";
    }

    public class Behaviour : Component { public bool enabled = true; }
    public class MonoBehaviour : Behaviour { }

    public class Transform : Component, IEnumerable
    {
        private Transform _parent;
        private readonly List<Transform> _children = new List<Transform>();
        public Vector3 localPosition = Vector3.zero;
        public Quaternion localRotation = Quaternion.identity;
        public Vector3 localScale = Vector3.one;

        public new string name { get => gameObject.name; set => gameObject.name = value; }
        public Transform parent { get => _parent; set => SetParent(value, true); }
        public int childCount => _children.Count;
        public Transform GetChild(int i) => _children[i];
        public IEnumerator GetEnumerator() => _children.ToList().GetEnumerator();
        public Transform root { get { var t = this; while (t._parent != null) t = t._parent; return t; } }

        public void SetParent(Transform p, bool worldPositionStays = true)
        {
            Matrix4x4 w = localToWorldMatrix; var wp = position; var wr = rotation; var ws = lossyScale;
            _parent?._children.Remove(this);
            _parent = p;
            p?._children.Add(this);
            if (worldPositionStays)
            {
                var ps = p != null ? p.lossyScale : Vector3.one;
                localScale = new Vector3(ws.x / ps.x, ws.y / ps.y, ws.z / ps.z);
                position = wp; rotation = wr;
            }
        }

        public Matrix4x4 localToWorldMatrix
        {
            get
            {
                var l = Matrix4x4.TRS(localPosition, localRotation, localScale);
                return _parent != null ? _parent.localToWorldMatrix * l : l;
            }
        }
        public Matrix4x4 worldToLocalMatrix => localToWorldMatrix.inverse;
        public Vector3 position
        {
            get => _parent != null ? _parent.localToWorldMatrix.MultiplyPoint3x4(localPosition) : localPosition;
            set => localPosition = _parent != null ? _parent.worldToLocalMatrix.MultiplyPoint3x4(value) : value;
        }
        public Quaternion rotation
        {
            get => _parent != null ? _parent.rotation * localRotation : localRotation;
            set => localRotation = _parent != null ? Quaternion.Inverse(_parent.rotation) * value : value;
        }
        public Vector3 lossyScale => _parent != null ? Vector3.Scale(_parent.lossyScale, localScale) : localScale;
        public Vector3 forward => rotation * Vector3.forward;
        public Vector3 up => rotation * Vector3.up;
        public Vector3 right => rotation * Vector3.right;
        public void SetPositionAndRotation(Vector3 p, Quaternion r) { position = p; rotation = r; }
        public Vector3 TransformPoint(Vector3 p) => localToWorldMatrix.MultiplyPoint3x4(p);
        public Vector3 InverseTransformPoint(Vector3 p) => worldToLocalMatrix.MultiplyPoint3x4(p);
        public Vector3 TransformVector(Vector3 v) => localToWorldMatrix.MultiplyVector(v);
        public Vector3 InverseTransformVector(Vector3 v) => worldToLocalMatrix.MultiplyVector(v);
        public Vector3 TransformDirection(Vector3 v) => rotation * v;
        public Vector3 InverseTransformDirection(Vector3 v) => Quaternion.Inverse(rotation) * v;
        public void Rotate(Vector3 axis, float deg) => localRotation = localRotation * Quaternion.AngleAxis(deg, axis);
        public Transform Find(string path)
        {
            var t = this;
            foreach (var part in path.Split('/'))
            {
                t = t._children.FirstOrDefault(c => c.name == part);
                if (t == null) return null;
            }
            return t;
        }
        public new T[] GetComponentsInChildren<T>(bool inactive = false) where T : class
        {
            var list = new List<T>();
            void Walk(Transform t)
            {
                if (!inactive && !t.gameObject.activeSelf) return;
                list.AddRange(t.gameObject.Components.OfType<T>());
                foreach (var c in t._children) Walk(c);
            }
            Walk(this);
            return list.ToArray();
        }
    }

    public enum SkinQuality { Auto, Bone1, Bone2, Bone4 }
    public enum TextureFormat { RGBA32 = 4, ARGB32 = 5, RGB24 = 3, DXT1 = 10, DXT5 = 12 }
    public enum TextureWrapMode { Repeat, Clamp }
    public enum FilterMode { Point, Bilinear, Trilinear }

    public class Texture : Object
    {
        public virtual int width { get; protected set; }
        public virtual int height { get; protected set; }
        public TextureWrapMode wrapMode;
        public FilterMode filterMode = FilterMode.Bilinear;
        public int anisoLevel;
    }

    public class Texture2D : Texture
    {
        public Color32[] Pixels;
        public Texture2D(int w, int h, TextureFormat f = TextureFormat.RGBA32, bool mip = true, bool linear = false) { width = w; height = h; Pixels = new Color32[w * h]; }
        public Texture2D(int w, int h) : this(w, h, TextureFormat.RGBA32) { }
        public void SetPixels32(Color32[] px) => Pixels = (Color32[])px.Clone();
        public Color32[] GetPixels32() => (Color32[])Pixels.Clone();
        public void SetPixel(int x, int y, Color c) => Pixels[y * width + x] = c;
        public Color GetPixel(int x, int y) => Pixels[Mathf.Clamp(y, 0, height - 1) * width + Mathf.Clamp(x, 0, width - 1)];
        public void Apply(bool a = true, bool b = false) { }
        public void Compress(bool hq) { }
        public static Texture2D blackTexture => new Texture2D(4, 4);
        public static Texture2D whiteTexture { get { var t = new Texture2D(4, 4); for (int i = 0; i < 16; i++) t.Pixels[i] = new Color32(255, 255, 255, 255); return t; } }
    }

    public class Shader : Object
    {
        public static Shader Find(string n) => new Shader { name = n };
        public int GetPropertyCount() => 0;
        public string GetPropertyName(int i) => "";
        public Rendering.ShaderPropertyType GetPropertyType(int i) => Rendering.ShaderPropertyType.Float;
    }

    public class Material : Object
    {
        public Shader shader = new Shader { name = "Custom/Creature" };
        private readonly Dictionary<string, object> _p = new Dictionary<string, object>();
        public Material(Shader s) { shader = s; }
        public Material(Material m) { if (m != null) { shader = m.shader; foreach (var kv in m._p) _p[kv.Key] = kv.Value; } }
        public Texture mainTexture { get => GetTexture("_MainTex"); set => SetTexture("_MainTex", value); }
        public Color color { get => GetColor("_Color"); set => SetColor("_Color", value); }
        public bool HasProperty(string n) => n == "_MainTex" || n == "_Color" || _p.ContainsKey(n);
        public void SetTexture(string n, Texture t) => _p[n] = t;
        public Texture GetTexture(string n) => _p.TryGetValue(n, out var o) ? o as Texture : null;
        public void SetColor(string n, Color c) => _p[n] = c;
        public Color GetColor(string n) => _p.TryGetValue(n, out var o) && o is Color c ? c : Color.white;
        public void SetFloat(string n, float f) => _p[n] = f;
        public float GetFloat(string n) => _p.TryGetValue(n, out var o) && o is float f ? f : 0f;
        public void EnableKeyword(string k) { }
        public void DisableKeyword(string k) { }
    }

    public class Mesh : Object
    {
        public Vector3[] vertices = new Vector3[0], normals = new Vector3[0];
        public Vector2[] uv = new Vector2[0];
        public int[] triangles = new int[0];
        public BoneWeight[] boneWeights = new BoneWeight[0];
        public Matrix4x4[] bindposes = new Matrix4x4[0];
        public Rendering.IndexFormat indexFormat;
        public Bounds bounds;
        public bool isReadable = true;
        public int vertexCount => vertices.Length;
        public void SetVertices(List<Vector3> v) => vertices = v.ToArray();
        public void SetNormals(List<Vector3> v) => normals = v.ToArray();
        public void SetUVs(int ch, List<Vector2> v) { if (ch == 0) uv = v.ToArray(); }
        public void SetTriangles(List<int> t, int sub) => triangles = t.ToArray();
        public void SetTriangles(int[] t, int sub) => triangles = (int[])t.Clone();
        public int[] GetTriangles(int sub) => triangles;
        public void RecalculateTangents() { }
        public void RecalculateNormals() { }
        public void RecalculateBounds()
        {
            if (vertices.Length == 0) return;
            var mn = vertices[0]; var mx = vertices[0];
            foreach (var v in vertices) { mn = Vector3.Min(mn, v); mx = Vector3.Max(mx, v); }
            bounds = new Bounds((mn + mx) * 0.5f, mx - mn);
        }
        public int subMeshCount = 1;
    }

    public class Renderer : Component
    {
        public bool enabled = true;
        public Material sharedMaterial;
        public Material[] sharedMaterials { get => sharedMaterial != null ? new[] { sharedMaterial } : new Material[0]; set => sharedMaterial = value?.FirstOrDefault(); }
        public Material material { get => sharedMaterial; set => sharedMaterial = value; }
        public Rendering.ShadowCastingMode shadowCastingMode;
        public bool receiveShadows = true;
        public Bounds bounds;
    }

    public class SkinnedMeshRenderer : Renderer
    {
        public Mesh sharedMesh;
        public Transform[] bones = new Transform[0];
        public Transform rootBone;
        public bool updateWhenOffscreen;
        public SkinQuality quality;
        public Bounds localBounds;
    }

    public class MeshRenderer : Renderer { }
    public class MeshFilter : Component { public Mesh sharedMesh; public Mesh mesh { get => sharedMesh; set => sharedMesh = value; } }
    public class Animator : Behaviour { }

    public struct LOD
    {
        public float screenRelativeTransitionHeight; public Renderer[] renderers;
        public LOD(float h, Renderer[] r) { screenRelativeTransitionHeight = h; renderers = r; }
    }

    public class LODGroup : Component
    {
        private LOD[] _lods = new LOD[0];
        public void SetLODs(LOD[] l) => _lods = l;
        public LOD[] GetLODs() => _lods;
        public void RecalculateBounds() { }
        public int lodCount => _lods.Length;
    }

    public class Collider : Component { public bool enabled = true; }
    public class BoxCollider : Collider { public Vector3 center, size; }

    namespace Rendering
    {
        public enum ShadowCastingMode { Off, On, TwoSided, ShadowsOnly }
        public enum IndexFormat { UInt16, UInt32 }
        public enum ShaderPropertyType { Color, Vector, Float, Range, Texture, Int }
    }
}
