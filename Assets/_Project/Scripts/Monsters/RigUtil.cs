using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Helpers to find bones in any imported rig (Mixamo, Biped, Blender...) by name,
    /// and to turn a model that was imported facing backwards.
    /// </summary>
    public static class RigUtil
    {
        /// <summary>"mixamorig:LeftUpLeg" -> "leftupleg", "Bip01 L Thigh" -> "bip01lthigh".</summary>
        public static string Norm(string boneName)
        {
            string s = boneName.ToLowerInvariant().Replace("mixamorig", "");
            return new string(s.Where(char.IsLetterOrDigit).ToArray());
        }

        public static int Depth(Transform t, Transform root)
        {
            int d = 0;
            while (t != null && t != root) { t = t.parent; d++; }
            return d;
        }

        public static bool Has(Transform t, params string[] keys)
        {
            string n = Norm(t.name);
            return keys.Any(k => n.Contains(k));
        }

        /// <summary>All bones under root whose name contains one of the keys and none of the excluded words.</summary>
        public static List<Transform> Find(Transform root, string[] keys, params string[] exclude)
        {
            return root.GetComponentsInChildren<Transform>(true)
                .Where(t => t != root && Has(t, keys) && !Has(t, exclude))
                .OrderBy(t => Depth(t, root))
                .ToList();
        }

        /// <summary>The shallowest bone matching the keys (e.g. the hips).</summary>
        public static Transform First(Transform root, string[] keys, params string[] exclude) =>
            Find(root, keys, exclude).FirstOrDefault();

        /// <summary>Head bone (for the screamer face), or null.</summary>
        public static Transform FindHead(Transform root) =>
            First(root, new[] { "head" }, "end", "top", "nub", "hair") ??
            First(root, new[] { "jaw", "mouth", "fang", "mandible", "chelicer", "eye", "skull" }, "end", "nub");

        /// <summary>
        /// The child that continues the limb (skips twist / roll helpers): the child with the most descendants.
        /// </summary>
        public static Transform NextInLimb(Transform bone)
        {
            Transform best = null;
            int bestCount = -1;
            foreach (Transform c in bone)
            {
                if (Has(c, "twist", "roll")) continue;
                int n = c.GetComponentsInChildren<Transform>(true).Length;
                if (n > bestCount) { best = c; bestCount = n; }
            }
            return best;
        }

        /// <summary>
        /// World position of every vertex of a skinned mesh in its current pose, skinned by hand with its main bone
        /// (bone matrix x bind pose). Works in the editor too, unlike renderer bounds / BakeMesh which are often wrong
        /// for FBX exported with a scale. mainBone[i] = index in smr.bones of the bone that moves vertex i (-1 = none).
        /// </summary>
        public static Vector3[] SkinnedVertices(SkinnedMeshRenderer smr, out int[] mainBone)
        {
            var mesh = smr.sharedMesh;
            var verts = mesh.vertices;
            var weights = mesh.boneWeights;
            var binds = mesh.bindposes;
            var bones = smr.bones;
            var result = new Vector3[verts.Length];
            mainBone = new int[verts.Length];
            var cache = new Matrix4x4?[bones.Length];
            Matrix4x4 meshToWorld = smr.transform.localToWorldMatrix;
            for (int i = 0; i < verts.Length; i++)
            {
                int bi = i < weights.Length ? weights[i].boneIndex0 : -1;
                bool ok = bi >= 0 && bi < bones.Length && bi < binds.Length && bones[bi] != null;
                mainBone[i] = ok ? bi : -1;
                if (!ok) { result[i] = meshToWorld.MultiplyPoint3x4(verts[i]); continue; }
                if (cache[bi] == null) cache[bi] = bones[bi].localToWorldMatrix * binds[bi];
                result[i] = cache[bi].Value.MultiplyPoint3x4(verts[i]);
            }
            return result;
        }

        /// <summary>
        /// If the model looks backwards (its "front" point is behind its centre), turn it 180° around the monster.
        /// </summary>
        public static bool FaceForward(Transform monster, Transform model, Vector3 frontWorld, Vector3 centreWorld)
        {
            Vector3 a = monster.InverseTransformPoint(frontWorld), b = monster.InverseTransformPoint(centreWorld);
            if (a.z >= b.z) return false;
            model.RotateAround(monster.position, monster.up, 180f);
            return true;
        }
    }
}
