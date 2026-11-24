using System;
using System.Collections.Generic;
using System.Numerics;
using PEPlugin.SDX;
using Xunit;

namespace PmxEditorMcp.Tests
{
    public sealed class ViewCameraAnglesTests : IDisposable
    {
        private const int Digits = 3;

        private readonly ComposedScreenFixture _fixture = new ComposedScreenFixture();

        public void Dispose()
        {
            _fixture.Dispose();
        }

        [Fact]
        public void TheDefaultViewIsReadAsTheCentreWithNoRotationAndTheDistance()
        {
            View(new Vector3(0f, 10f, 0f), new Vector3(0f, 0f, 0f), 45f);

            IDictionary<string, object> value = ComposedScreenFixture.Value(
                _fixture.Call(ViewCameraAngles.GetToolName, ComposedScreenFixture.Arguments()));

            Near(new[] { 0.0, 10.0, 0.0 }, value["center"]);
            Near(new[] { 0.0, 0.0, 0.0 }, value["rotation"]);
            Assert.Equal(45.0, Convert.ToDouble(value["distance"]), Digits);
        }

        [Theory]
        [InlineData(10f, 20f, 30f)]
        [InlineData(-25f, 170f, 0f)]
        [InlineData(60f, -90f, -45f)]
        public void TheRotationIsReadInTheOrderTheEditorTurnsAVmdCameraBy(float x, float y, float z)
        {
            View(new Vector3(1f, 2f, 3f), new Vector3(x, y, z), 30f);

            IDictionary<string, object> value = ComposedScreenFixture.Value(
                _fixture.Call(ViewCameraAngles.GetToolName, ComposedScreenFixture.Arguments()));

            Near(new double[] { x, y, z }, value["rotation"]);
            Near(new[] { 1.0, 2.0, 3.0 }, value["center"]);
            Assert.Equal(30.0, Convert.ToDouble(value["distance"]), Digits);
        }

        [Fact]
        public void AViewAlmostStraightDownStillReadsTheYTurnFromWhatIsLeftOfTheLevelLine()
        {
            _fixture.View.CameraPosition = new V3(0.00002f, -20f, 0f);
            _fixture.View.CameraTarget = new V3(0f, 10f, 0f);
            _fixture.View.CameraUpVector = new V3(1f, 0f, 0f);

            IDictionary<string, object> value = ComposedScreenFixture.Value(
                _fixture.Call(ViewCameraAngles.GetToolName, ComposedScreenFixture.Arguments()));

            Assert.Equal(90.0, Convert.ToDouble(((object[])value["rotation"])[1]), Digits);
        }

        [Fact]
        public void ADistanceTooShortToKeepTheLeftOutTiltInSinglesIsRefusedWithoutMovingTheView()
        {
            View(new Vector3(0f, 10f, 0f), new Vector3(45f, 0f, 0f), 45f);

            Assert.Equal(ToolEnvelope.InvalidArgument, ComposedScreenFixture.Code(_fixture.Call(
                ViewCameraAngles.SetToolName,
                ComposedScreenFixture.Arguments(ComposedScreenFixture.Given("distance", 0.0000001)))));

            Assert.Null(_fixture.View.CameraPositionSet);
        }

        [Fact]
        public void ADistanceThatWouldRoundAwayTheLevelLineOfAViewAlmostStraightUpIsRefusedWithoutMovingTheView()
        {
            _fixture.View.CameraPosition = new V3(200f + (1f / 65536f), -50f, 10f);
            _fixture.View.CameraTarget = new V3(200f, 10f, 10f);
            _fixture.View.CameraUpVector = new V3(1f, 0f, 0f);

            Assert.Equal(ToolEnvelope.InvalidArgument, ComposedScreenFixture.Code(_fixture.Call(
                ViewCameraAngles.SetToolName,
                ComposedScreenFixture.Arguments(ComposedScreenFixture.Given("distance", 20)))));

            Assert.Null(_fixture.View.CameraPositionSet);
        }

        [Fact]
        public void ADistanceThatWouldRoundAwayOneLevelComponentIsRefusedWithoutMovingTheView()
        {
            _fixture.View.CameraPosition = new V3(200f + (1f / 65536f), -50f, -1f / 65536f);
            _fixture.View.CameraTarget = new V3(200f, 10f, 0f);
            _fixture.View.CameraUpVector = new V3(1f, 0f, 0f);

            Assert.Equal(ToolEnvelope.InvalidArgument, ComposedScreenFixture.Code(_fixture.Call(
                ViewCameraAngles.SetToolName,
                ComposedScreenFixture.Arguments(ComposedScreenFixture.Given("distance", 20)))));

            Assert.Null(_fixture.View.CameraPositionSet);
        }

        [Fact]
        public void ALongerDistanceAloneKeepsAViewAlmostStraightUpOnItsOwnLine()
        {
            _fixture.View.CameraPosition = new V3(1f + (1f / 8388608f), -35f, 1f);
            _fixture.View.CameraTarget = new V3(1f, 10f, 1f);
            _fixture.View.CameraUpVector = new V3(1f, 0f, 0f);

            ComposedScreenFixture.Value(_fixture.Call(
                ViewCameraAngles.SetToolName,
                ComposedScreenFixture.Arguments(ComposedScreenFixture.Given("distance", 90))));

            Assert.Equal(1f + (1f / 4194304f), _fixture.View.CameraPositionSet.X);
            Assert.Equal(-80f, _fixture.View.CameraPositionSet.Y);
            Assert.Equal(1f, _fixture.View.CameraPositionSet.Z);
            Assert.Equal(1f, _fixture.View.CameraUpSet.X);
        }

        [Fact]
        public void TheCentreAloneMovesAViewTurnedARightAngle()
        {
            View(new Vector3(0f, 10f, 0f), new Vector3(0f, 0f, 0f), 45f);
            ComposedScreenFixture.Value(_fixture.Call(
                ViewCameraAngles.SetToolName,
                ComposedScreenFixture.Arguments(
                    ComposedScreenFixture.Given("center", new object[] { 0, 10, 0 }),
                    ComposedScreenFixture.Given("rotation", new object[] { 0, 90, 0 }),
                    ComposedScreenFixture.Given("distance", 30))));

            IDictionary<string, object> value = ComposedScreenFixture.Value(_fixture.Call(
                ViewCameraAngles.SetToolName,
                ComposedScreenFixture.Arguments(ComposedScreenFixture.Given("center", new object[] { 0, 10, 1 }))));

            Near(new[] { 0.0, 90.0, 0.0 }, value["rotation"]);
            Near(new[] { 0.0, 10.0, 1.0 }, value["center"]);
        }

        [Fact]
        public void ADistanceAloneKeepsTheScreenSidewaysOfAViewFacingAFaceFromAbove()
        {
            float a = 1f / 1048576f;
            _fixture.View.CameraPosition = new V3(200f + (16f * a), 20f, -10f * a);
            _fixture.View.CameraTarget = new V3(200f, 10f, 0f);
            _fixture.View.CameraUpVector = new V3(0f, 1f, 0f);
            Vector3 heldSight = new Vector3(-16f * a, -10f, 10f * a);
            Vector3 heldSide = Vector3.Normalize(Vector3.Cross(new Vector3(0f, 1f, 0f), heldSight));

            ComposedScreenFixture.Value(_fixture.Call(
                ViewCameraAngles.SetToolName,
                ComposedScreenFixture.Arguments(ComposedScreenFixture.Given("distance", 6))));

            PEPlugin.Pmd.IPEVector3 position = _fixture.View.CameraPositionSet;
            PEPlugin.Pmd.IPEVector3 up = _fixture.View.CameraUpSet;
            Vector3 sight = new Vector3(200f - position.X, 10f - position.Y, 0f - position.Z);
            Vector3 side = Vector3.Normalize(Vector3.Cross(new Vector3(up.X, up.Y, up.Z), sight));
            Assert.True(Vector3.Dot(heldSide, side) > Math.Cos(Math.PI / 180.0));
        }

        [Fact]
        public void TheCentreAloneMovesAViewWhoseRotationStaysTheSameInSingles()
        {
            _fixture.View.CameraPosition = new V3(30f, 10f, 1f / 1048576f);
            _fixture.View.CameraTarget = new V3(0f, 10f, 0f);
            _fixture.View.CameraUpVector = new V3(0f, 1f, 0f);

            IDictionary<string, object> value = ComposedScreenFixture.Value(_fixture.Call(
                ViewCameraAngles.SetToolName,
                ComposedScreenFixture.Arguments(ComposedScreenFixture.Given("center", new object[] { 0, 10, 32 }))));

            Near(new[] { 0.0, 10.0, 32.0 }, value["center"]);
            Near(new[] { 0.0, 90.0, 0.0 }, value["rotation"]);
        }

        [Fact]
        public void TheCentreAloneMovesAViewTurnedAboutHalfWayRound()
        {
            _fixture.View.CameraPosition = new V3(-1f / 1048576f, 10f, 30f);
            _fixture.View.CameraTarget = new V3(0f, 10f, 0f);
            _fixture.View.CameraUpVector = new V3(0f, 1f, 0f);

            IDictionary<string, object> value = ComposedScreenFixture.Value(_fixture.Call(
                ViewCameraAngles.SetToolName,
                ComposedScreenFixture.Arguments(ComposedScreenFixture.Given("center", new object[] { 64, 10, 0 }))));

            Near(new[] { 64.0, 10.0, 0.0 }, value["center"]);
        }

        [Fact]
        public void AViewOnItsCentreIsSetRightAgainByARotationAndADistanceKeepingItsCentre()
        {
            _fixture.View.CameraPosition = new V3(0f, 10f, 0f);
            _fixture.View.CameraTarget = new V3(0f, 10f, 0f);
            _fixture.View.CameraUpVector = new V3(0f, 1f, 0f);

            IDictionary<string, object> value = ComposedScreenFixture.Value(_fixture.Call(
                ViewCameraAngles.SetToolName,
                ComposedScreenFixture.Arguments(
                    ComposedScreenFixture.Given("rotation", new object[] { 0, 0, 0 }),
                    ComposedScreenFixture.Given("distance", 10))));

            Near(new[] { 0.0, 10.0, 0.0 }, value["center"]);
            Assert.Equal(10.0, Convert.ToDouble(value["distance"]), Digits);
        }

        [Fact]
        public void AViewLookingAlongItsUpIsNotReadAsAngles()
        {
            _fixture.View.CameraPosition = new V3(0f, 20f, 0f);
            _fixture.View.CameraTarget = new V3(0f, 10f, 0f);
            _fixture.View.CameraUpVector = new V3(0f, 1f, 0f);

            Assert.Equal(ToolEnvelope.NotApplicable, ComposedScreenFixture.Code(
                _fixture.Call(ViewCameraAngles.GetToolName, ComposedScreenFixture.Arguments())));
            Assert.Equal(ToolEnvelope.NotApplicable, ComposedScreenFixture.Code(_fixture.Call(
                ViewCameraAngles.SetToolName,
                ComposedScreenFixture.Arguments(ComposedScreenFixture.Given("distance", 30)))));
            Assert.Null(_fixture.View.CameraPositionSet);
        }

        [Fact]
        public void AViewLookingAlongItsUpIsSetRightAgainByARotationAloneKeepingItsCentreAndDistance()
        {
            _fixture.View.CameraPosition = new V3(0f, 20f, 0f);
            _fixture.View.CameraTarget = new V3(0f, 10f, 0f);
            _fixture.View.CameraUpVector = new V3(0f, 1f, 0f);

            IDictionary<string, object> value = ComposedScreenFixture.Value(_fixture.Call(
                ViewCameraAngles.SetToolName,
                ComposedScreenFixture.Arguments(ComposedScreenFixture.Given("rotation", new object[] { 0, 0, 0 }))));

            Near(new[] { 0.0, 10.0, 0.0 }, value["center"]);
            Near(new[] { 0.0, 0.0, 0.0 }, value["rotation"]);
            Assert.Equal(10.0, Convert.ToDouble(value["distance"]), Digits);
        }

        [Fact]
        public void TheGivenCentreRotationAndDistanceBecomeTheViewTheEditorWouldShowForThem()
        {
            View(new Vector3(0f, 10f, 0f), new Vector3(0f, 0f, 0f), 45f);

            ComposedScreenFixture.Value(_fixture.Call(
                ViewCameraAngles.SetToolName,
                ComposedScreenFixture.Arguments(
                    ComposedScreenFixture.Given("center", new object[] { 1, 2, 3 }),
                    ComposedScreenFixture.Given("rotation", new object[] { 10, 20, 30 }),
                    ComposedScreenFixture.Given("distance", 30))));

            Vector3 position;
            Vector3 up;
            Expected(new Vector3(1f, 2f, 3f), new Vector3(10f, 20f, 30f), 30f, out position, out up);
            NearPoint(position, _fixture.View.CameraPositionSet);
            NearPoint(new Vector3(1f, 2f, 3f), _fixture.View.CameraTargetSet);
            NearPoint(up, _fixture.View.CameraUpSet);
        }

        [Fact]
        public void WhatIsLeftOutKeepsTheCurrentValue()
        {
            View(new Vector3(0f, 10f, 0f), new Vector3(15f, 40f, 0f), 45f);

            ComposedScreenFixture.Value(_fixture.Call(
                ViewCameraAngles.SetToolName,
                ComposedScreenFixture.Arguments(ComposedScreenFixture.Given("center", new object[] { 0, 5, 0 }))));

            Vector3 position;
            Vector3 up;
            Expected(new Vector3(0f, 5f, 0f), new Vector3(15f, 40f, 0f), 45f, out position, out up);
            NearPoint(position, _fixture.View.CameraPositionSet);
            NearPoint(up, _fixture.View.CameraUpSet);
        }

        [Fact]
        public void ADistanceThatIsNotPositiveIsRefusedWithoutMovingTheView()
        {
            View(new Vector3(0f, 10f, 0f), new Vector3(0f, 0f, 0f), 45f);

            foreach (object distance in new object[] { 0, -5, "10" })
            {
                Assert.Equal(ToolEnvelope.InvalidArgument, ComposedScreenFixture.Code(_fixture.Call(
                    ViewCameraAngles.SetToolName,
                    ComposedScreenFixture.Arguments(ComposedScreenFixture.Given("distance", distance)))));
            }

            Assert.Null(_fixture.View.CameraPositionSet);
        }

        [Fact]
        public void ADistanceTooShortToPartTheViewFromTheCentreInSinglesIsRefusedWithoutMovingTheView()
        {
            View(new Vector3(0f, 10f, 0f), new Vector3(0f, 0f, 0f), 45f);

            Assert.Equal(ToolEnvelope.InvalidArgument, ComposedScreenFixture.Code(_fixture.Call(
                ViewCameraAngles.SetToolName,
                ComposedScreenFixture.Arguments(
                    ComposedScreenFixture.Given("center", new object[] { 0, 10, 10 }),
                    ComposedScreenFixture.Given("rotation", new object[] { 0, 0, 0 }),
                    ComposedScreenFixture.Given("distance", 0.0000001)))));

            Assert.Null(_fixture.View.CameraPositionSet);
        }

        private static void Expected(Vector3 center, Vector3 degrees, float distance, out Vector3 position, out Vector3 up)
        {
            float toRadian = (float)(Math.PI / 180.0);
            Matrix4x4 turn = Matrix4x4.CreateFromYawPitchRoll(
                -degrees.Y * toRadian, -degrees.X * toRadian, -degrees.Z * toRadian);
            Vector3 forward = Vector3.TransformNormal(Vector3.UnitZ, turn);
            position = center - (distance * forward);
            up = Vector3.TransformNormal(Vector3.UnitY, turn);
        }

        private void View(Vector3 center, Vector3 degrees, float distance)
        {
            Vector3 position;
            Vector3 up;
            Expected(center, degrees, distance, out position, out up);
            _fixture.View.CameraPosition = new V3(position.X, position.Y, position.Z);
            _fixture.View.CameraTarget = new V3(center.X, center.Y, center.Z);
            _fixture.View.CameraUpVector = new V3(up.X, up.Y, up.Z);
        }

        private static void Near(double[] wanted, object found)
        {
            object[] given = (object[])found;
            Assert.Equal(wanted.Length, given.Length);
            for (int at = 0; at < wanted.Length; at++)
            {
                Assert.Equal(wanted[at], Convert.ToDouble(given[at]), Digits);
            }
        }

        private static void NearPoint(Vector3 wanted, PEPlugin.Pmd.IPEVector3 found)
        {
            Assert.NotNull(found);
            Assert.Equal(wanted.X, found.X, Digits);
            Assert.Equal(wanted.Y, found.Y, Digits);
            Assert.Equal(wanted.Z, found.Z, Digits);
        }
    }
}
