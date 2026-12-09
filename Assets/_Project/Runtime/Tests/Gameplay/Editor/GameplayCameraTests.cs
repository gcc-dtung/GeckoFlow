using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    public class GameplayCameraTests
    {
        [Test]
        public void TopDown90Camera_UsesTopDownViewAndPicksGeckoPlane()
        {
            var root = new GameObject("TopDownCameraTest");
            try
            {
                var camera = root.AddComponent<Camera>();
                var layout = root.AddComponent<GameplayLayout>();
                layout.Init(camera);
                Assert.AreEqual(90f, camera.transform.eulerAngles.x, 1e-3f);
                Assert.AreEqual(30f, camera.transform.position.y, 1e-3f);
                Assert.AreEqual(0f, camera.transform.position.z, 1e-3f);
                Assert.Less(Vector3.Angle(camera.transform.forward, Vector3.down), 1e-3f);
                AssertPicksGeckoPlane(root, camera, layout);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void Angled45Camera_UsesPhysicalViewAndPicksGeckoPlane()
        {
            var root = new GameObject("RealCameraTest");
            try
            {
                var camera = root.AddComponent<Camera>();
                var layout = root.AddComponent<GameplayLayout>();
                var layoutSo = new SerializedObject(layout);
                layoutSo.FindProperty("cameraPitch").floatValue = 45f;
                layoutSo.ApplyModifiedPropertiesWithoutUndo();
                layout.Init(camera);
                Assert.AreEqual(45f, camera.transform.eulerAngles.x, 1e-3f);
                Assert.AreEqual(30f, camera.transform.position.y, 1e-3f);
                Assert.AreEqual(-30f, camera.transform.position.z, 1e-3f);
                Assert.Less(Vector3.Angle(camera.transform.forward, -camera.transform.position), 1e-3f);
                AssertPicksGeckoPlane(root, camera, layout);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static void AssertPicksGeckoPlane(GameObject root, Camera camera, GameplayLayout layout)
        {
            var drag = root.AddComponent<DragController>();
            var so = new SerializedObject(drag);
            so.FindProperty("cam").objectReferenceValue = camera;
            so.ApplyModifiedPropertiesWithoutUndo();
            var method = typeof(DragController).GetMethod("TryScreenToBoardPlane", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (var delta in new[] { new Vector2(-2, -2), Vector2.zero, new Vector2(2, 2) })
            {
                var target = new Vector3(layout.Current.Board.center.x + delta.x,
                    BoardView.GeckoY, layout.Current.Board.center.y + delta.y);
                Vector2 screen = camera.WorldToScreenPoint(target);
                object[] args = { screen, Vector3.zero };
                Assert.IsTrue((bool)method.Invoke(drag, args));
                var result = (Vector3)args[1];
                Assert.AreEqual(target.x, result.x, 1e-3f);
                Assert.AreEqual(target.z, result.z, 1e-3f);
            }
        }
    }
}
