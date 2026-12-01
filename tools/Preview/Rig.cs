using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace WildFauna.Preview
{
    /// <summary>
    /// Rebuilds a vanilla creature's transform hierarchy (rest pose) from a rig dump written by the in-game test
    /// harness (<c>-Mode rig</c>): every node with its root-space position, axes and local scale.
    /// </summary>
    internal static class Rig
    {
        private static readonly Regex Line = new Regex(@"^(\s*)(.+?) p=\((.+?)\) X=\((.+?)\) Y=\((.+?)\) Z=\((.+?)\) ls=(\S+)\s*(.*)$");
        private static readonly Regex Num = new Regex(@"-?\d+,\d+");

        internal static string Dir = Path.Combine(AppContext.BaseDirectory, "rigs");

        internal static GameObject Load(string rigName)
        {
            var path = Path.Combine(Dir, "rig_" + rigName + ".txt");
            var stack = new List<(int depth, Transform t)>();
            GameObject root = null;
            foreach (var raw in File.ReadAllLines(path))
            {
                var m = Line.Match(raw);
                if (!m.Success) continue;
                int depth = m.Groups[1].Value.Length / 2;
                string name = m.Groups[2].Value;
                var p = V(m.Groups[3].Value); var X = V(m.Groups[4].Value); var Y = V(m.Groups[5].Value); var Z = V(m.Groups[6].Value);
                float ls = F(m.Groups[7].Value);
                var go = new GameObject(name);
                while (stack.Count > 0 && stack[stack.Count - 1].depth >= depth) stack.RemoveAt(stack.Count - 1);
                if (stack.Count > 0) go.transform.SetParent(stack[stack.Count - 1].t, false);
                else root = go;
                go.transform.localScale = Vector3.one * ls;
                // orthonormalise the (2-decimal) axes
                var z = Z.normalized; var x = (X - Vector3.Dot(X, z) * z).normalized; var y = Vector3.Cross(z, x);
                if (Vector3.Dot(y, Y) < 0f) Console.WriteLine($"[rig] {name}: mirrored axes");
                go.transform.rotation = Quaternion.FromAxes(x, y, z);
                go.transform.position = p;
                if (m.Groups[8].Value.Contains("Animator")) go.AddComponent<Animator>();
                if (m.Groups[8].Value.Contains("LevelEffects")) go.AddComponent<LevelEffects>();
                if (m.Groups[8].Value.Contains("LODGroup")) go.AddComponent<LODGroup>();
                if (m.Groups[8].Value.Contains("SkinnedMeshRenderer")) go.AddComponent<SkinnedMeshRenderer>();
                stack.Add((depth, go.transform));
            }
            if (root == null) throw new Exception("empty rig dump " + path);
            return root;
        }

        private static float F(string s) => float.Parse(s.Replace(',', '.'), CultureInfo.InvariantCulture);
        private static Vector3 V(string s)
        {
            var n = Num.Matches(s);
            return new Vector3(F(n[0].Value), F(n[1].Value), F(n[2].Value));
        }
    }
}
