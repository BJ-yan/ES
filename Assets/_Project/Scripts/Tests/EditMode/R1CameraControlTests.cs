using MingCounty.Gameplay.CameraControl;
using NUnit.Framework;
using UnityEngine;

namespace MingCounty.Tests.EditMode
{
    /// <summary>
    /// R1-M2（AC-10）2.5D 斜俯视镜头数学、方向对齐平移、边界限位、缩放曲线、阻尼与 UI 防穿透单测。
    /// </summary>
    public class R1CameraControlTests
    {
        [Test]
        public void HorizontalBasis_AlignsWithYawRotation()
        {
            IsometricCameraMath.ComputeHorizontalBasis(0f, out var fwd0, out var right0);
            Assert.That(fwd0.x, Is.EqualTo(0f).Within(0.001f));
            Assert.That(fwd0.z, Is.EqualTo(1f).Within(0.001f));
            Assert.That(right0.x, Is.EqualTo(1f).Within(0.001f));

            IsometricCameraMath.ComputeHorizontalBasis(90f, out var fwd90, out var right90);
            Assert.That(fwd90.x, Is.EqualTo(1f).Within(0.001f));
            Assert.That(fwd90.z, Is.EqualTo(0f).Within(0.001f));
            Assert.That(right90.x, Is.EqualTo(0f).Within(0.001f));
            Assert.That(right90.z, Is.EqualTo(-1f).Within(0.001f));
        }

        [Test]
        public void ClampFocus_EnforcesMapBoundsStrictly()
        {
            var min = new Vector2(-50f, -50f);
            var max = new Vector2(50f, 50f);

            var clamped = IsometricCameraMath.ClampFocus(new Vector3(120f, 9f, -99f), min, max);
            Assert.That(clamped.x, Is.EqualTo(50f).Within(0.001f));
            Assert.That(clamped.y, Is.EqualTo(0f).Within(0.001f));
            Assert.That(clamped.z, Is.EqualTo(-50f).Within(0.001f));
        }

        [Test]
        public void ZoomAndPitch_StayWithinConfiguredRange_AndDefaultDistanceMatches45Deg()
        {
            Assert.That(IsometricCameraMath.ClampDistance(3f, 15f, 80f), Is.EqualTo(15f));
            Assert.That(IsometricCameraMath.ClampDistance(150f, 15f, 80f), Is.EqualTo(80f));

            float pitchAtDefault = IsometricCameraMath.ComputePitchForDistance(40f, 15f, 80f, 40f, 45f, 38f, 54f);
            float pitchNear = IsometricCameraMath.ComputePitchForDistance(15f, 15f, 80f, 40f, 45f, 38f, 54f);
            float pitchFar = IsometricCameraMath.ComputePitchForDistance(80f, 15f, 80f, 40f, 45f, 38f, 54f);

            Assert.That(pitchAtDefault, Is.EqualTo(45f).Within(0.001f));
            Assert.That(pitchNear, Is.EqualTo(38f).Within(0.001f));
            Assert.That(pitchFar, Is.EqualTo(54f).Within(0.001f));
        }

        [Test]
        public void Controller_RespectsUiIsolation_ClampsBounds_AndResetsTo45Deg()
        {
            var go = new GameObject("TestCamera");
            try
            {
                go.AddComponent<UnityEngine.Camera>();
                var controller = go.AddComponent<IsometricCameraController>();
                controller.SnapToInitialPose();

                // 模拟鼠标在 UI 上：滚轮缩放必须被拦截
                controller.PointerOverUiOverride = () => true;
                float beforeDist = controller.TargetDistance;
                Assert.That(controller.ApplyZoomInput(3f), Is.False);
                Assert.That(controller.TargetDistance, Is.EqualTo(beforeDist).Within(0.001f));

                // 模拟鼠标回到 3D 视口：缩放与平移生效，且不越界
                controller.PointerOverUiOverride = () => false;
                Assert.That(controller.ApplyZoomInput(2f), Is.True);
                Assert.That(controller.TargetDistance, Is.LessThan(beforeDist));

                controller.ApplyPanInput(1f, 1f, 20f); // 极大步长测试边界限位
                Assert.That(controller.TargetFocus.x, Is.LessThanOrEqualTo(controller.BoundsMax.x));
                Assert.That(controller.TargetFocus.z, Is.LessThanOrEqualTo(controller.BoundsMax.y));

                // R1 v1.3.2 HD-2D：默认锁定固定 45° 朝向（allowYawRotation == false）
                Assert.That(controller.AllowYawRotation, Is.False);
                Assert.That(controller.ApplyYawDelta(75f), Is.False);
                Assert.That(controller.TargetYaw, Is.EqualTo(0f).Within(0.001f));

                // 开启调试开关后仍支持水平旋转，且复位可恢复 0° 朝向与 45° 俯视角
                controller.AllowYawRotation = true;
                Assert.That(controller.ApplyYawDelta(75f), Is.True);
                controller.StepSimulation(0.2f);
                Assert.That(controller.TargetYaw, Is.EqualTo(75f).Within(0.001f));

                // 复位并平滑逼近默认 45° 俯视角、0° 朝向与初始焦点
                controller.ResetCamera();
                for (int i = 0; i < 60; i++)
                {
                    controller.StepSimulation(0.05f);
                }

                Assert.That(controller.CurrentFocus.x, Is.EqualTo(0f).Within(0.05f));
                Assert.That(controller.CurrentFocus.z, Is.EqualTo(0f).Within(0.05f));
                Assert.That(controller.CurrentDistance, Is.EqualTo(controller.DefaultDistance).Within(0.1f));
                Assert.That(controller.CurrentYaw, Is.EqualTo(0f).Within(0.2f));
                Assert.That(controller.CurrentPitch, Is.EqualTo(45f).Within(0.1f));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
