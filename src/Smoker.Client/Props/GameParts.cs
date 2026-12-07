using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The ignition tools' moving parts cut from the game's own models (tools/art/gameart.py writes them from the
    /// local install into Generated/toolparts.bin, embedded in this DLL): each part's mesh with the game's UVs, normals and
    /// tangents, its pivot (the part's rest localPosition, rest pose closed), and which of the game prefab's materials
    /// each submesh draws with; plus the points the flames and clips use (wick, jet...). The game's meshes aren't
    /// readable at runtime, so this geometry has to come with the mod; the materials never do: they are the game's own,
    /// taken from the item prefabs (GameModels.PreloadTools). Missing or unreadable data leaves Available false and
    /// the tools fall back to the procedural models (ToolArt).</summary>
    internal static class GameParts
    {
        internal sealed class Part
        {
            public string Name;
            public Vector3 Pivot;
            public Vector3[] Vertices, Normals;
            public Vector4[] Tangents;
            public Vector2[] Uvs;
            public int[][] Submeshes;
            public byte[] MaterialSlots;
            private Mesh _mesh;

            public Mesh Mesh(string tool)
            {
                if (_mesh != null)
                {
                    return _mesh;
                }

                var m = new Mesh { name = $"smoker_game_{tool}_{Name}" };
                m.vertices = Vertices;
                m.normals = Normals;
                m.tangents = Tangents;
                m.uv = Uvs;
                m.subMeshCount = Submeshes.Length;
                for (var i = 0; i < Submeshes.Length; i++)
                {
                    m.SetTriangles(Submeshes[i], i, false);
                }

                m.RecalculateBounds();
                m.UploadMeshData(true);
                UnityEngine.Object.DontDestroyOnLoad(m);
                _mesh = m;
                return m;
            }
        }

        private static Dictionary<string, Dictionary<string, Part>> _tools;
        private static readonly Dictionary<string, Vector3> Points = new Dictionary<string, Vector3>();
        private static readonly Dictionary<string, float> Scalars = new Dictionary<string, float>();
        private static bool _tried;

        public static bool Available => Load();

        public static bool Has(string tool) => Load() && _tools.ContainsKey(tool);

        public static Part Get(string tool, string part) =>
            Load() && _tools.TryGetValue(tool, out var parts) && parts.TryGetValue(part, out var p) ? p : null;

        public static Vector3 Point(string name, Vector3 fallback) => Load() && Points.TryGetValue(name, out var v) ? v : fallback;

        public static float Scalar(string name, float fallback) => Load() && Scalars.TryGetValue(name, out var v) ? v : fallback;

        private static bool Load()
        {
            if (_tools != null)
            {
                return true;
            }

            if (_tried)
            {
                return false;
            }

            _tried = true;
            try
            {
                using (var s = typeof(GameParts).Assembly.GetManifestResourceStream("Smoker.toolparts.bin"))
                {
                    if (s == null)
                    {
                        SmokerPlugin.Logger.LogWarning("Smoker: this build has no game tool parts (tools/art/gameart.py wasn't run): the tools are the procedural models");
                        return false;
                    }

                    _tools = Read(new BinaryReader(s));
                }

                SmokerPlugin.Logger.LogInfo($"Smoker: game tool parts: {string.Join(", ", _tools.Keys)}");
                return true;
            }
            catch (Exception ex)
            {
                _tools = null;
                SmokerPlugin.Logger.LogWarning($"Smoker: game tool parts unreadable, the tools are the procedural models: {ex.Message}");
                return false;
            }
        }

        private static string Name(BinaryReader r) => Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte()));

        private static Vector3 V3(BinaryReader r) => new Vector3 { x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle() };

        private static Dictionary<string, Dictionary<string, Part>> Read(BinaryReader r)
        {
            if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "NTP3")
            {
                throw new InvalidDataException("not an NTP3 part file");
            }

            for (int i = 0, n = r.ReadInt32(); i < n; i++)
            {
                var k = Name(r);
                Points[k] = V3(r);
            }

            for (int i = 0, n = r.ReadInt32(); i < n; i++)
            {
                var k = Name(r);
                Scalars[k] = r.ReadSingle();
            }

            var tools = new Dictionary<string, Dictionary<string, Part>>();
            for (int t = 0, nt = r.ReadInt32(); t < nt; t++)
            {
                var tool = Name(r);
                var parts = new Dictionary<string, Part>();
                for (int p = 0, np = r.ReadInt32(); p < np; p++)
                {
                    var part = new Part { Name = Name(r), Pivot = V3(r) };
                    var nv = r.ReadInt32();
                    var ns = r.ReadInt32();
                    part.Vertices = new Vector3[nv];
                    part.Normals = new Vector3[nv];
                    part.Tangents = new Vector4[nv];
                    part.Uvs = new Vector2[nv];
                    for (var i = 0; i < nv; i++) part.Vertices[i] = V3(r);
                    for (var i = 0; i < nv; i++) part.Normals[i] = V3(r);
                    for (var i = 0; i < nv; i++) part.Tangents[i] = new Vector4 { x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(), w = r.ReadSingle() };
                    for (var i = 0; i < nv; i++) part.Uvs[i] = new Vector2 { x = r.ReadSingle(), y = r.ReadSingle() };
                    part.Submeshes = new int[ns][];
                    part.MaterialSlots = new byte[ns];
                    for (var s = 0; s < ns; s++)
                    {
                        part.MaterialSlots[s] = r.ReadByte();
                        var ni = r.ReadInt32();
                        var idx = new int[ni];
                        for (var i = 0; i < ni; i++)
                        {
                            idx[i] = r.ReadUInt16();
                        }

                        part.Submeshes[s] = idx;
                    }

                    parts[part.Name] = part;
                }

                tools[tool] = parts;
            }

            return tools;
        }
    }
}
