using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using PEPlugin.Pmx;
using PEPlugin.SDX;
using Xunit;

namespace PmxEditorMcp.Tests
{
    public sealed class ModelEditAutoLuminousFormulaTests : IDisposable
    {
        private const string ToolName = "model_edit_auto_luminous";

        private const string InvalidArgument = "TOOL_INVALID_ARGUMENT";

        private readonly ComposedEditFixture _fixture = new ComposedEditFixture();

        public void Dispose()
        {
            _fixture.Dispose();
        }

        [Theory]
        [InlineData("1/2", 0d)]
        [InlineData("1.0/2", 0.5d)]
        [InlineData("max(1,2)/4", 0.5d)]
        [InlineData("3/2*2", 2d)]
        [InlineData("int(2.7)/2", 1d)]
        [InlineData("abs(-3)/2", 1d)]
        [InlineData("7%3", 1d)]
        [InlineData("7.5%2", 1.5d)]
        [InlineData("2+3*4", 14d)]
        [InlineData("(2+3)*4", 20d)]
        [InlineData("10-2-3", 5d)]
        [InlineData("-2*3", -6d)]
        [InlineData("2*-3", -6d)]
        [InlineData("1<<4", 16d)]
        [InlineData("256>>2", 64d)]
        [InlineData("6&3", 2d)]
        [InlineData("6|3", 7d)]
        [InlineData("6^3", 5d)]
        [InlineData("6 And 3", 2d)]
        [InlineData("6 or 3", 7d)]
        [InlineData("6 xor 3", 5d)]
        [InlineData("~5", -6d)]
        [InlineData("!0", 1d)]
        [InlineData("!2", 0d)]
        [InlineData("1<2", 1d)]
        [InlineData("2<=2", 1d)]
        [InlineData("3>2", 1d)]
        [InlineData("3>=4", 0d)]
        [InlineData("2==2", 1d)]
        [InlineData("2!=2", 0d)]
        [InlineData("1&&0", 0d)]
        [InlineData("1||0", 1d)]
        [InlineData("0.5&&2", 1d)]
        [InlineData("1+2<4", 1d)]
        [InlineData("6&3==2", 0d)]
        [InlineData("(1,2)", 1d)]
        [InlineData("1e2*1", 100d)]
        [InlineData("1.5E-1*1", 0.15d)]
        [InlineData("2.5e+1*1", 25d)]
        [InlineData("1e-3*2", 0.002d)]
        public void TheOperatorsAndTheirOrderMatchThePlugin(string formula, double expected)
        {
            AssertRed(formula, expected);
        }

        [Theory]
        [InlineData("abs(-3)", 3d)]
        [InlineData("sin(0.5)", 0.479425538604203d)]
        [InlineData("cos(0.5)", 0.87758256189037276d)]
        [InlineData("tan(0.5)", 0.54630248984379048d)]
        [InlineData("acos(0.5)", 1.0471975511965979d)]
        [InlineData("asin(0.5)", 0.52359877559829893d)]
        [InlineData("atan(0.5)", 0.46364760900080609d)]
        [InlineData("atan2(1,2)", 0.46364760900080609d)]
        [InlineData("atan2s(1,2)", 0.57379180882521663d)]
        [InlineData("sinh(0.5)", 0.52109530549374738d)]
        [InlineData("cosh(0.5)", 1.1276259652063807d)]
        [InlineData("tanh(0.5)", 0.46211715726000974d)]
        [InlineData("round(0.5)", 0d)]
        [InlineData("round(1.5)", 2d)]
        [InlineData("round(2.5)", 2d)]
        [InlineData("trunc(-1.5)", -1d)]
        [InlineData("ceiling(1.2)", 2d)]
        [InlineData("floor(-1.2)", -2d)]
        [InlineData("frac(-1.25)", 0.75d)]
        [InlineData("exp(1)", 2.7182818284590451d)]
        [InlineData("exp2(3)", 8d)]
        [InlineData("ln(2)", 0.69314718055994529d)]
        [InlineData("log(100)", 2d)]
        [InlineData("log2(8)", 3d)]
        [InlineData("logv(8,2)", 3d)]
        [InlineData("pow(2,10)", 1024d)]
        [InlineData("sign(-3)", -1d)]
        [InlineData("sign(-3.5)", -1d)]
        [InlineData("sqrt(16)", 4d)]
        [InlineData("min(1,2)", 1d)]
        [InlineData("max(1,2)", 2d)]
        [InlineData("pi()", 3.1415926535897931d)]
        [InlineData("saturate(1.5)", 1d)]
        [InlineData("saturate(-1)", 0d)]
        [InlineData("saturate(0.25)", 0.25d)]
        [InlineData("length(-2)", 2d)]
        [InlineData("length(3,4)", 5d)]
        [InlineData("length(1,2,2)", 3d)]
        [InlineData("lerp(1,3,0.25)", 1.5d)]
        [InlineData("int(2.7)", 2d)]
        [InlineData("int(-2.7)", -2d)]
        [InlineData("MAX(1,2)", 2d)]
        public void TheFunctionsMatchThePlugin(string formula, double expected)
        {
            AssertRed(formula, expected);
        }

        [Fact]
        public void RndIsAtLeastZeroAndBelowOne()
        {
            Vertices(1);

            Apply(Given("red", "rnd()"));

            Assert.InRange(_fixture.Model.Vertex[0].UVA2.X, 0f, 1f);
        }

        [Fact]
        public void TheVariableNamesIgnoreCase()
        {
            Vertices(1);
            ((FakeVertex)_fixture.Model.Vertex[0]).Position = new V3(1.5f, -2f, 3f);

            Apply(Given("red", "x*2+y"), Given("green", "X+x"));

            Assert.Equal(1f, _fixture.Model.Vertex[0].UVA2.X);
            Assert.Equal(3f, _fixture.Model.Vertex[0].UVA2.Y);
        }

        [Theory]
        [InlineData("+1", 1d)]
        [InlineData("2147483648", 2147483648d)]
        public void AFormulaThatIsOnlyANumberIsReadAsThatNumber(string formula, double expected)
        {
            AssertRed(formula, expected);
        }

        [Theory]
        [InlineData("0.5")]
        [InlineData("0.25*2")]
        public void TheDecimalPointIsADotWhateverTheCulture(string formula)
        {
            CultureInfo held = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
            try
            {
                AssertRed(formula, 0.5d);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = held;
            }
        }

        [Theory]
        [InlineData("1+")]
        [InlineData("foo")]
        [InlineData("foo(1)")]
        [InlineData("max(1)")]
        [InlineData("1/0")]
        [InlineData("(1")]
        [InlineData("1)")]
        [InlineData("")]
        [InlineData("--3")]
        [InlineData("~1.5")]
        [InlineData("\"a\"")]
        [InlineData("1 2")]
        [InlineData("()")]
        [InlineData("2147483648+0")]
        [InlineData("2e*1")]
        [InlineData("pi")]
        [InlineData("1,5")]
        [InlineData("base")]
        [InlineData("sign(0.0/0)")]
        public void AFormulaThePluginCannotComputeIsRefused(string formula)
        {
            Vertices(1);

            IDictionary<string, object> envelope = _fixture.Call(
                ToolName,
                ComposedEditFixture.Arguments(
                    Given("operation", "apply"), Given("all", true), Given("red", formula)));

            Assert.Equal(InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.Contains("red", ComposedEditFixture.Message(envelope));
            Assert.Equal(0, _fixture.Commits);
        }

        [Fact]
        public void TheSettingLogOfAutoLuminous4Sample5GivesTheValuesItsVerticesHold()
        {
            float[][] positions =
            {
                new[] { -1.0811415910720825f, 23.799999237060547f, 5.086371898651123f },
                new[] { -0.09238852560520172f, 20.83997917175293f, -5.076538562774658f },
                new[] { 1.0405434370040894f, 12.26628303527832f, 5.079432487487793f },
                new[] { 0f, 0f, 4.800000190734863f },
            };
            float[] red = { 7.606666564941406f, 6.254889965057373f, 4.212043762207031f, 0.5f };
            float[] phase = { -12.833333015441895f, -10.425782203674316f, -7.197458744049072f, -1f };
            foreach (float[] at in positions)
            {
                _fixture.Model.Vertex.Add(new FakeVertex(at[0], at[1], at[2]));
            }

            Apply(
                Given("colorType", "hsv"),
                Given("textureMode", "multiply"),
                Given("textureSubtract", "0"),
                Given("popup", "0"),
                Given("q", "atan2s(x,z)"),
                Given("red", "q + y*0.3"),
                Given("green", "0.8"),
                Given("blue", "1"),
                Given("power", "1.5"),
                Given("interval", "2"),
                Given("phase", "-2 * q - y*0.5"),
                Given("rectBlink", false),
                Given("morphName", "ALMorph1"),
                Given("morphPower", "base+y/8"));

            IPXMorph morph = Assert.Single(_fixture.Model.Morph);
            for (int at = 0; at < positions.Length; at++)
            {
                IPXVertex vertex = _fixture.Model.Vertex[at];
                Near(new[] { 0.2f, 0.7f, 2f, 10f }, vertex.UVA1);
                Near(new[] { red[at], 0.8f, 1f, 1.5f }, vertex.UVA2);
                Near(new[] { 0f, phase[at], 0f, 0f }, vertex.UVA3);
                IPXUVMorphOffset offset = morph.Offsets.Cast<IPXUVMorphOffset>()
                    .Single(one => ReferenceEquals(one.Vertex, vertex));
                Near(new[] { 0f, 0f, 0f, positions[at][1] / 8f }, offset.Offset);
            }
        }

        private void AssertRed(string formula, double expected)
        {
            Vertices(1);

            Apply(Given("red", formula));

            Assert.Equal((float)expected, _fixture.Model.Vertex[0].UVA2.X);
        }

        private void Apply(params KeyValuePair<string, object>[] given)
        {
            KeyValuePair<string, object>[] arguments = new[] { Given("operation", "apply"), Given("all", true) }
                .Concat(given)
                .ToArray();
            ComposedEditFixture.Value(_fixture.Call(ToolName, ComposedEditFixture.Arguments(arguments)));
        }

        private void Vertices(int count)
        {
            for (int at = 0; at < count; at++)
            {
                _fixture.Model.Vertex.Add(new FakeVertex());
            }
        }

        private static KeyValuePair<string, object> Given(string name, object value)
        {
            return ComposedEditFixture.Given(name, value);
        }

        private static void Near(float[] expected, V4 actual)
        {
            const double Tolerance = 5e-7;
            Assert.InRange(actual.X, expected[0] - Tolerance, expected[0] + Tolerance);
            Assert.InRange(actual.Y, expected[1] - Tolerance, expected[1] + Tolerance);
            Assert.InRange(actual.Z, expected[2] - Tolerance, expected[2] + Tolerance);
            Assert.InRange(actual.W, expected[3] - Tolerance, expected[3] + Tolerance);
        }
    }
}
