using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace WildFauna
{
    /// <summary>
    /// Disk cache of the generated bodies (skin mesh with weights, coat atlas pixels, trophy head). Building them takes a
    /// few seconds at game start; with the cache only the first start after an update pays for it. The key covers the
    /// mod build (assembly id – plans, coats and algorithms are code), the creature and the vanilla rig's rest pose
    /// (a Valheim update that changes a skeleton invalidates the entry). Stale files are simply left behind.
    /// </summary>
    internal static partial class BodyBuilder
    {
        /// <summary>Cache folder; null switches caching off (preview tool, tests).</summary>
        internal static string CacheDir;
        private const int CacheFormat = 1;

        private static string CacheKey(Ctx x, string name, bool trophy)
        {
            if (CacheDir == null) return null;
            var sb = new StringBuilder();
            sb.Append(CacheFormat).Append('|').Append(typeof(BodyBuilder).Assembly.ManifestModule.ModuleVersionId).Append('|')
              .Append(name).Append('|').Append(trophy).Append('|').Append(x.Bones.Count);
            foreach (var b in x.Bones)
            {
                var p = x.P(b);
                sb.Append('|').Append(b.name).Append(Mathf.RoundToInt(p.x * 1e4f)).Append(',').Append(Mathf.RoundToInt(p.y * 1e4f)).Append(',').Append(Mathf.RoundToInt(p.z * 1e4f));
            }
            using (var sha = SHA1.Create())
            {
                var h = sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
                var hex = new StringBuilder(name).Append('_');
                for (int i = 0; i < 8; i++) hex.Append(h[i].ToString("x2"));
                return hex.ToString();
            }
        }

        private static bool LoadCache(string key, bool trophy, out MeshData mesh, out Color32[] px, out MeshData trophyData)
        {
            mesh = null; px = null; trophyData = null;
            if (key == null) return false;
            var path = Path.Combine(CacheDir, key + ".wfb");
            if (!File.Exists(path)) return false;
            try
            {
                using (var fs = File.OpenRead(path))
                using (var gz = new GZipStream(fs, CompressionMode.Decompress))
                using (var r = new BinaryReader(gz))
                {
                    if (r.ReadInt32() != CacheFormat) return false;
                    mesh = ReadMesh(r);
                    int n = r.ReadInt32();
                    if (n != Atlas * Atlas) { mesh = null; return false; }
                    var bytes = r.ReadBytes(n * 4);
                    px = new Color32[n];
                    for (int i = 0; i < n; i++) px[i] = new Color32(bytes[i * 4], bytes[i * 4 + 1], bytes[i * 4 + 2], bytes[i * 4 + 3]);
                    if (r.ReadBoolean()) trophyData = ReadMesh(r);
                }
                if (trophy && trophyData == null) { mesh = null; px = null; return false; }
                return true;
            }
            catch (Exception e)
            {
                WildFaunaPlugin.Log.LogDebug($"body cache {key}: {e.Message}");
                mesh = null; px = null; trophyData = null;
                return false;
            }
        }

        private static void SaveCache(string key, MeshData mesh, Color32[] px, MeshData trophyData)
        {
            if (key == null || mesh == null || px == null) return;
            try
            {
                Directory.CreateDirectory(CacheDir);
                var path = Path.Combine(CacheDir, key + ".wfb");
                var tmp = path + ".tmp";
                using (var fs = File.Create(tmp))
                using (var gz = new GZipStream(fs, System.IO.Compression.CompressionLevel.Fastest))
                using (var w = new BinaryWriter(gz))
                {
                    w.Write(CacheFormat);
                    WriteMesh(w, mesh);
                    w.Write(px.Length);
                    var bytes = new byte[px.Length * 4];
                    for (int i = 0; i < px.Length; i++) { bytes[i * 4] = px[i].r; bytes[i * 4 + 1] = px[i].g; bytes[i * 4 + 2] = px[i].b; bytes[i * 4 + 3] = px[i].a; }
                    w.Write(bytes);
                    w.Write(trophyData != null);
                    if (trophyData != null) WriteMesh(w, trophyData);
                }
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception e) { WildFaunaPlugin.Log.LogDebug($"body cache write {key}: {e.Message}"); }
        }

        private static void WriteMesh(BinaryWriter w, MeshData m)
        {
            w.Write(m.V.Count);
            for (int i = 0; i < m.V.Count; i++)
            {
                var v = m.V[i]; var n = m.N[i]; var uv = m.UV[i]; var b = m.W[i];
                w.Write(v.x); w.Write(v.y); w.Write(v.z); w.Write(n.x); w.Write(n.y); w.Write(n.z); w.Write(uv.x); w.Write(uv.y);
                w.Write((short)b.boneIndex0); w.Write((short)b.boneIndex1); w.Write((short)b.boneIndex2); w.Write((short)b.boneIndex3);
                w.Write(b.weight0); w.Write(b.weight1); w.Write(b.weight2); w.Write(b.weight3);
                w.Write(m.Occ[i]);
            }
            w.Write(m.T.Count);
            foreach (var t in m.T) w.Write(t);
        }

        private static MeshData ReadMesh(BinaryReader r)
        {
            var m = new MeshData();
            int n = r.ReadInt32();
            for (int i = 0; i < n; i++)
            {
                var v = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                var nn = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                var uv = new Vector2(r.ReadSingle(), r.ReadSingle());
                var b = new BoneWeight { boneIndex0 = r.ReadInt16(), boneIndex1 = r.ReadInt16(), boneIndex2 = r.ReadInt16(), boneIndex3 = r.ReadInt16() };
                b.weight0 = r.ReadSingle(); b.weight1 = r.ReadSingle(); b.weight2 = r.ReadSingle(); b.weight3 = r.ReadSingle();
                m.AddRaw(v, nn, uv, b, r.ReadSingle());
            }
            int t = r.ReadInt32();
            for (int i = 0; i < t; i++) m.T.Add(r.ReadInt32());
            return m;
        }
    }
}
