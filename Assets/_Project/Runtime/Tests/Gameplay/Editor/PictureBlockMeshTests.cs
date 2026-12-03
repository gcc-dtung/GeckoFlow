using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GeckoGo.Features.Gameplay.Tests
{
    public class PictureBlockMeshTests
    {
        [TestCase(15, 0f)]
        [TestCase(32, 0f)]
        [TestCase(15, 45f)]
        [TestCase(32, 45f)]
        public void DataGameBlock_FitsCellsAndEatingRemovesOnlyTargetPixel(int size, float angle)
        {
            var source = AssetDatabase.LoadAssetAtPath<Mesh>(
                "Assets/_Project/Source/Art/InGame/Meshes/DataGame/PixelBlockSource.asset");
            Assert.IsNotNull(source);
            Vector3 originalVertex = source.vertices[0];
            var root = new GameObject("PictureBlockTest");
            try
            {
                var filter = root.AddComponent<MeshFilter>();
                root.AddComponent<MeshRenderer>();
                var view = root.AddComponent<PictureView>();
                var layout = root.AddComponent<GameplayLayout>();
                var serialized = new SerializedObject(view);
                serialized.FindProperty("meshFilter").objectReferenceValue = filter;
                serialized.FindProperty("pixelMesh").objectReferenceValue = source;
                serialized.FindProperty("seamlessPixels").boolValue = true;
                serialized.FindProperty("pixelViewAngle").floatValue = angle;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var model = new PictureModel(size, size, new int[size * size]);
                view.Init(model, new[] { Color.yellow }, layout);
                var mesh = filter.sharedMesh;
                Assert.AreEqual(IndexFormat.UInt32, mesh.indexFormat);
                int stride = mesh.vertexCount / (size * size);
                Assert.GreaterOrEqual(stride, source.vertexCount);
                var vertices = mesh.vertices;
                var first = new Bounds(vertices[0], Vector3.zero);
                var next = new Bounds(vertices[stride], Vector3.zero);
                for (int i = 0; i < stride; i++)
                {
                    first.Encapsulate(vertices[i]);
                    next.Encapsulate(vertices[stride + i]);
                }
                float step = view.CellToWorld(0, 1).x - view.CellToWorld(0, 0).x;
                Assert.AreEqual(step, first.size.x, 1e-4f);
                float depth = angle > 0f ? step * 0.2f : PictureGeometry.PixelHeight;
                Assert.GreaterOrEqual(first.size.z, step - 1e-4f);
                Assert.LessOrEqual(first.size.z, step + depth + 1e-4f);
                Assert.AreEqual(first.max.x, next.min.x, 1e-4f);
                Assert.AreEqual(0.05f, first.min.y, 1e-4f);
                Assert.AreEqual(0.05f + depth, first.max.y, 1e-4f);
                // The compensated view retains square cell spacing at both ends of the grid.
                Assert.AreEqual(step, view.CellToWorld(0, 0).z - view.CellToWorld(1, 0).z, 1e-4f);
                bool visibleFront = false;
                var normals = mesh.normals;
                for (int i = 0; i < stride; i++)
                {
                    Assert.IsFalse(float.IsNaN(vertices[i].x) || float.IsNaN(vertices[i].y) || float.IsNaN(vertices[i].z));
                    Assert.AreEqual(1f, normals[i].magnitude, 1e-3f);
                    if (normals[i].y > 0.4f && normals[i].z < -0.6f) visibleFront = true;
                }
                if (angle == 45f) Assert.IsTrue(visibleFront, "Front faces must be visible from the gameplay camera.");
                Assert.AreEqual(originalVertex, source.vertices[0], "Source mesh must remain unchanged.");

                // Chỉ hàng dưới cùng đang lộ và có thể bị ăn.
                int targetStart = (size - 1) * size * stride;
                Assert.IsTrue(model.EatPixel(size - 1, 0));
                typeof(PictureView).GetMethod("LateUpdate",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(view, null);
                var eaten = mesh.vertices;
                for (int i = targetStart; i < targetStart + stride; i++) Assert.AreEqual(eaten[targetStart], eaten[i]);
                for (int i = targetStart + stride; i < targetStart + stride * 2; i++) Assert.AreEqual(vertices[i], eaten[i]);
                Assert.AreEqual(size * size - 1, model.PixelsLeft);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
