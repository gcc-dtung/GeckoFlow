using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SnackyGo.Features.Gameplay.Tests
{
    public class PictureBlockMeshTests
    {
        [TestCase(15)]
        [TestCase(32)]
        public void DataGameBlock_PreservesSourceShapeAndEatingRemovesOnlyTargetPixel(int size)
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
                // Bề sâu khối = khoảng hàng để kiểm mesh nguồn chỉ bị phóng đều (mặc định 0,87 chừa dải mặt trước).
                serialized.FindProperty("cellDepthRatio").floatValue = 1f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var model = new PictureModel(size, size, new int[size * size]);
                view.Init(model, new[] { Color.yellow }, layout);
                var mesh = filter.sharedMesh;
                Assert.AreEqual(IndexFormat.UInt32, mesh.indexFormat);
                int stride = mesh.vertexCount / (size * size);
                Assert.AreEqual(source.vertexCount, stride, "No extra filler geometry below the source block.");
                Assert.AreEqual(source.triangles.Length * size * size, mesh.triangles.Length);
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
                float sourceSpan = Mathf.Max(source.bounds.size.x, source.bounds.size.z);
                float scale = step / sourceSpan;
                float depth = source.bounds.size.y * scale;
                Assert.AreEqual(source.bounds.size.z * scale, first.size.z, 1e-4f);
                Assert.AreEqual(first.max.x, next.min.x, 1e-4f);
                Assert.AreEqual(0.05f, first.min.y, 1e-4f);
                Assert.AreEqual(0.05f + depth, first.max.y, 1e-4f);
                Assert.AreEqual(first.max.y, view.SurfaceY, 1e-4f);
                Assert.AreEqual(view.SurfaceY, view.CellToWorld(0, 0).y, 1e-4f);
                Assert.AreEqual(step, view.CellToWorld(0, 0).z - view.CellToWorld(1, 0).z, 1e-4f);
                var normals = mesh.normals;
                Vector3 center = view.CellToWorld(0, 0) - filter.transform.position;
                var sourceVertices = source.vertices;
                var sourceNormals = source.normals;
                for (int i = 0; i < source.vertexCount; i++)
                {
                    Vector3 s = sourceVertices[i];
                    Vector3 expected = new Vector3(
                        center.x + (s.x - source.bounds.center.x) * scale,
                        0.05f + (s.y - source.bounds.min.y) * scale,
                        center.z + (s.z - source.bounds.center.z) * scale);
                    Assert.Less(Vector3.Distance(expected, vertices[i]), 1e-4f, "Source shape must only be uniformly scaled.");
                    Assert.Less(Vector3.Distance(sourceNormals[i].normalized, normals[i]), 1e-4f);
                }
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
