using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    public class GeckoSkinEyesTests
    {
        private GameObject _instance;
        private GeckoSkin _skin;
        private Animator _animator;
        private static readonly MethodInfo ApplyEyeLids = typeof(GeckoSkin).GetMethod(
            "ApplyEyeLids", BindingFlags.Instance | BindingFlags.NonPublic);

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/InGame/GeckoSkin.prefab");
            Assert.IsNotNull(prefab);
            _instance = Object.Instantiate(prefab);
            _skin = _instance.GetComponent<GeckoSkin>();
            _animator = _instance.GetComponentInChildren<Animator>(true);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_instance);
        }

        [Test]
        public void LockedEyes_IdleClipsDoNotStretchHeadMesh()
        {
            _skin.SetEyesClosed(true);
            var renderer = _animator.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var mesh = new Mesh();
            try
            {
                float smallest = float.MaxValue;
                float largest = 0f;
                foreach (var clip in _animator.runtimeAnimatorController.animationClips)
                {
                    for (int frame = 0; frame <= 96; frame++)
                    {
                        clip.SampleAnimation(_animator.gameObject, clip.length * frame / 96f);
                        ApplyEyeLids.Invoke(_skin, null);
                        renderer.BakeMesh(mesh);
                        mesh.RecalculateBounds();
                        float size = mesh.bounds.size.magnitude;
                        Assert.IsFalse(float.IsNaN(size) || float.IsInfinity(size), clip.name);
                        smallest = Mathf.Min(smallest, size);
                        largest = Mathf.Max(largest, size);
                    }
                }

                Assert.Greater(smallest, 0f);
                Assert.Less(largest, smallest * 1.1f, "Idle must not pull locked eyelids into long triangles.");
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void CapturingClosedPose_PreservesCurrentRigPose()
        {
            var clip = _animator.runtimeAnimatorController.animationClips[0];
            clip.SampleAnimation(_animator.gameObject, clip.length * 0.4f);
            var transforms = _animator.GetComponentsInChildren<Transform>(true);
            var positions = new Vector3[transforms.Length];
            var rotations = new Quaternion[transforms.Length];
            var scales = new Vector3[transforms.Length];
            for (int i = 0; i < transforms.Length; i++)
            {
                positions[i] = transforms[i].localPosition;
                rotations[i] = transforms[i].localRotation;
                scales[i] = transforms[i].localScale;
            }

            _skin.SetEyesClosed(true);

            for (int i = 0; i < transforms.Length; i++)
            {
                Assert.Less(Vector3.Distance(positions[i], transforms[i].localPosition), 1e-6f, transforms[i].name);
                Assert.Less(Quaternion.Angle(rotations[i], transforms[i].localRotation), 0.05f, transforms[i].name);
                Assert.Less(Vector3.Distance(scales[i], transforms[i].localScale), 1e-6f, transforms[i].name);
            }
        }

        [Test]
        public void UnlockedEyes_ReturnControlToIdleAnimation()
        {
            _skin.SetEyesClosed(true);
            ApplyEyeLids.Invoke(_skin, null);
            _skin.SetEyesClosed(false);
            var clip = _animator.runtimeAnimatorController.animationClips[0];
            clip.SampleAnimation(_animator.gameObject, clip.length * 0.5f);
            var transforms = _animator.GetComponentsInChildren<Transform>(true);
            var poses = new Matrix4x4[transforms.Length];
            for (int i = 0; i < transforms.Length; i++)
            {
                poses[i] = transforms[i].localToWorldMatrix;
            }

            ApplyEyeLids.Invoke(_skin, null);

            for (int i = 0; i < transforms.Length; i++)
            {
                Assert.AreEqual(poses[i], transforms[i].localToWorldMatrix, transforms[i].name);
            }
        }
    }
}
