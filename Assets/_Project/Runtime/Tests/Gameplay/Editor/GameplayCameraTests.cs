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

        // Bảng nghiêng theo camera như BoardView.ApplyTilt; chạm vào điểm ở độ cao khớp tắc kè phải ra đúng điểm sàn bảng bên dưới.
        private static void AssertPicksGeckoPlane(GameObject root, Camera camera, GameplayLayout layout)
        {
            var boardGo = new GameObject("Board");
            boardGo.transform.SetParent(root.transform, false);
            var board = boardGo.AddComponent<BoardView>();
            Rect rect = layout.Current.Board;
            Vector3 pivot = new Vector3(rect.center.x, 0f, rect.center.y);
            Quaternion tilt = Quaternion.Euler(-(90f - layout.CameraPitch), 0f, 0f);
            boardGo.transform.SetPositionAndRotation(pivot - (tilt * pivot), tilt);

            var drag = root.AddComponent<DragController>();
            var so = new SerializedObject(drag);
            so.FindProperty("cam").objectReferenceValue = camera;
            so.ApplyModifiedPropertiesWithoutUndo();
            typeof(DragController).GetField("_boardView", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(drag, board);
            var method = typeof(DragController).GetMethod("TryScreenToBoardPlane", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (var delta in new[] { new Vector2(-2, -2), Vector2.zero, new Vector2(2, 2) })
            {
                var local = new Vector3(rect.center.x + delta.x, BoardView.GeckoY, rect.center.y + delta.y);
                Vector2 screen = camera.WorldToScreenPoint(boardGo.transform.TransformPoint(local));
                object[] args = { screen, Vector3.zero };
                Assert.IsTrue((bool)method.Invoke(drag, args));
                Vector3 result = boardGo.transform.InverseTransformPoint((Vector3)args[1]);
                Assert.AreEqual(local.x, result.x, 1e-3f);
                Assert.AreEqual(local.z, result.z, 1e-3f);
                Assert.AreEqual(0f, result.y, 1e-3f);
            }
        }
    }
}
