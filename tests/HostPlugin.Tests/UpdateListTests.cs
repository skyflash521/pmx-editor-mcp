using System;
using System.Collections.Generic;
using PEPlugin.Pmd;
using Xunit;

namespace PmxEditorMcp.Tests
{
    [Collection(TimedCollection.Name)]
    public sealed class UpdateListTests : IDisposable
    {
        private readonly GeneratedToolFixture _fixture = new GeneratedToolFixture();

        public void Dispose()
        {
            _fixture.Dispose();
        }

        [Fact]
        public void EveryListIsBuiltAgainInOneCall()
        {
            IDictionary<string, object> envelope = _fixture.Call(
                "session_update_list", ComposedEditFixture.Given("page", "All"));

            Assert.True((bool)envelope["ok"]);
            Assert.Equal(new[] { UpdateObject.All }, _fixture.Form.Updated);
        }
    }
}
