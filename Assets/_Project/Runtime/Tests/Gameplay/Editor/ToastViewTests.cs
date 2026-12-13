using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    public class ToastViewTests
    {
        private GameObject _root;
        private RectTransform _body;
        private ToastView _toast;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Toast", typeof(RectTransform), typeof(CanvasGroup));
            _body = (RectTransform)_root.transform;
            _body.sizeDelta = new Vector2(440f, 88f);

            var textGo = new GameObject("Text", typeof(RectTransform));
            textGo.transform.SetParent(_root.transform, false);
            var text = textGo.AddComponent<TextMeshProUGUI>();
            text.fontSize = 40f;
            text.enableWordWrapping = true;
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.sizeDelta = new Vector2(-56f, -24f);

            _toast = _root.AddComponent<ToastView>();
            var so = new SerializedObject(_toast);
            so.FindProperty("group").objectReferenceValue = _root.GetComponent<CanvasGroup>();
            so.FindProperty("text").objectReferenceValue = text;
            so.FindProperty("body").objectReferenceValue = _body;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
        }

        [Test]
        public void Show_CauNgan_GiuCoKhungGoc_CauDai_NoiNgang_QuaManHinhThiXuongDong()
        {
            _toast.Show("Tray full!");
            Assert.AreEqual(440f, _body.sizeDelta.x, 0.01f);
            Assert.AreEqual(88f, _body.sizeDelta.y, 0.01f);

            _toast.Show("Không còn rắn màu này trên bảng");
            Assert.Greater(_body.sizeDelta.x, 440f);
            Assert.LessOrEqual(_body.sizeDelta.x, 960f);
            Assert.AreEqual(88f, _body.sizeDelta.y, 0.01f);

            _toast.Show(string.Concat(System.Linq.Enumerable.Repeat("chữ rất dài ", 20)));
            Assert.AreEqual(960f, _body.sizeDelta.x, 0.01f);
            Assert.Greater(_body.sizeDelta.y, 88f);
        }
    }
}
