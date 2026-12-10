using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Xunit;

namespace PmxEditorMcp.SignatureDump.Tests
{
    public sealed class ExcludedBaselineBuilderTests
    {
        // 列挙結果の題材。凍結の対象が指す先を型ごとに複数持たせ、選ばれてはいけない隣——同じ
        // メンバーの別のオーバーロード・同じ型の別のメンバー・値の表現を狭めるだけの記載が
        // 指すメンバー・関わりのない型——も並べる。値は列挙器が実物へ書き出したものをそのまま使う。
        // 引数は名前・型・向き・省略可否を縦棒で区切って並べる。
        private static readonly object[][] SignatureRows =
        {
            new object[]
            {
                "PEPlugin.IPEBuilder.CreatePmd()",
                "PEPlugin.IPEBuilder", "PEPlugin.Pmd.IPEPmd",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.IPEBuilder.CreatePmd(System.String)",
                "PEPlugin.IPEBuilder", "PEPlugin.Pmd.IPEPmd",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "path|System.String|In|false" },
            },
            new object[]
            {
                "PEPlugin.IPEBuilder.CreateVertex()",
                "PEPlugin.IPEBuilder", "PEPlugin.Pmd.IPEVertex",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.IPEBuilder.CreateVmd()",
                "PEPlugin.IPEBuilder", "PEPlugin.Vmd.IPEVmd",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.IPEBuilder.CreateVmd(PEPlugin.Pmd.IPEPmd)",
                "PEPlugin.IPEBuilder", "PEPlugin.Vmd.IPEVmd",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "pmd|PEPlugin.Pmd.IPEPmd|In|false" },
            },
            new object[]
            {
                "PEPlugin.IPEBuilder.CreateVmd(PEPlugin.Pmd.IPEPmd,System.String)",
                "PEPlugin.IPEBuilder", "PEPlugin.Vmd.IPEVmd",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "pmd|PEPlugin.Pmd.IPEPmd|In|false", "vmdPath|System.String|In|false" },
            },
            new object[]
            {
                "PEPlugin.IPEBuilder.CreateVmd(System.String[],System.String[])",
                "PEPlugin.IPEBuilder", "PEPlugin.Vmd.IPEVmd",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "boneNames|System.String[]|In|false", "morphNames|System.String[]|In|false" },
            },
            new object[]
            {
                "PEPlugin.IPEBuilder.CreateVme()",
                "PEPlugin.IPEBuilder", "PEPlugin.Vme.IPEVme",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.IPEBuilder.CreateVme(PEPlugin.Pmd.IPEPmd)",
                "PEPlugin.IPEBuilder", "PEPlugin.Vme.IPEVme",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "pmd|PEPlugin.Pmd.IPEPmd|In|false" },
            },
            new object[]
            {
                "PEPlugin.IPEBuilder.CreateXPmd()",
                "PEPlugin.IPEBuilder", "PEPlugin.Pmd.IPEXPmd",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.IPEBuilder.CreateXPmd(PEPlugin.Pmd.IPEPmd)",
                "PEPlugin.IPEBuilder", "PEPlugin.Pmd.IPEXPmd",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "pmd|PEPlugin.Pmd.IPEPmd|In|false" },
            },
            new object[]
            {
                "PEPlugin.IPECheckerPlugin.CheckPmx(PEPlugin.Pmx.IPXPmx)",
                "PEPlugin.IPECheckerPlugin", "System.Collections.Generic.IEnumerable<PEPlugin.PECheckResult>",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "pmx|PEPlugin.Pmx.IPXPmx|In|false" },
            },
            new object[]
            {
                "PEPlugin.IPEExportPlugin.Caption()",
                "PEPlugin.IPEExportPlugin", "System.String",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.IPEExportPlugin.Export(PEPlugin.Pmx.IPXPmx,System.String,PEPlugin.IPERunArgs)",
                "PEPlugin.IPEExportPlugin", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "pmx|PEPlugin.Pmx.IPXPmx|In|false", "path|System.String|In|false", "args|PEPlugin.IPERunArgs|In|false" },
            },
            new object[]
            {
                "PEPlugin.IPEExportPlugin.Ext()",
                "PEPlugin.IPEExportPlugin", "System.String",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.IPEImportPlugin.Caption()",
                "PEPlugin.IPEImportPlugin", "System.String",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.IPEImportPlugin.Ext()",
                "PEPlugin.IPEImportPlugin", "System.String",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.IPEImportPlugin.Import(System.String,PEPlugin.IPERunArgs)",
                "PEPlugin.IPEImportPlugin", "PEPlugin.Pmx.IPXPmx",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "path|System.String|In|false", "args|PEPlugin.IPERunArgs|In|false" },
            },
            new object[]
            {
                "PEPlugin.IPEPlugin.Description()",
                "PEPlugin.IPEPlugin", "System.String",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.IPEPlugin.Name()",
                "PEPlugin.IPEPlugin", "System.String",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.IPEPlugin.Option()",
                "PEPlugin.IPEPlugin", "PEPlugin.IPEPluginOption",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.IPERunArgs.Host()",
                "PEPlugin.IPERunArgs", "PEPlugin.IPEPluginHost",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.IPERunArgs.IsBootup()",
                "PEPlugin.IPERunArgs", "System.Boolean",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.IPERunArgs.ModulePath()",
                "PEPlugin.IPERunArgs", "System.String",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.IPEShortBuilder.Body()",
                "PEPlugin.IPEShortBuilder", "PEPlugin.Pmd.IPEBody",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.IPEShortBuilder.Bone()",
                "PEPlugin.IPEShortBuilder", "PEPlugin.Pmd.IPEBone",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.IPEShortBuilder.Expression()",
                "PEPlugin.IPEShortBuilder", "PEPlugin.Pmd.IPEExpression",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.IPESystemConnector.FindRegisteredPluginsFromMenuText(System.String,System.Boolean)",
                "PEPlugin.IPESystemConnector", "System.Int32[]",
                MemberKind.Method, false, false, false, OperationDirection.Read,
                new[] { "menuText|System.String|In|false", "contains|System.Boolean|In|true" },
            },
            new object[]
            {
                "PEPlugin.IPESystemConnector.GetShareObject(System.String,System.Boolean)",
                "PEPlugin.IPESystemConnector", "System.Object",
                MemberKind.Method, false, false, false, OperationDirection.Read,
                new[] { "key|System.String|In|false", "clear|System.Boolean|In|true" },
            },
            new object[]
            {
                "PEPlugin.IPESystemConnector.SetShareObject(System.String,System.Object)",
                "PEPlugin.IPESystemConnector", "System.Boolean",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "key|System.String|In|false", "obj|System.Object|In|false" },
            },
            new object[]
            {
                "PEPlugin.PECheckResult.Filter()",
                "PEPlugin.PECheckResult", "System.Int32",
                MemberKind.Property, false, true, true, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.PECheckResult.Text()",
                "PEPlugin.PECheckResult", "System.String",
                MemberKind.Property, false, true, true, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.PEPluginClass.Description()",
                "PEPlugin.PEPluginClass", "System.String",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.PEPluginClass.Dispose()",
                "PEPlugin.PEPluginClass", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.PEPluginClass.Name()",
                "PEPlugin.PEPluginClass", "System.String",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.PEPluginOption.Bootup()",
                "PEPlugin.PEPluginOption", "System.Boolean",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.PEPluginOption.RegisterMenu()",
                "PEPlugin.PEPluginOption", "System.Boolean",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.PEPluginOption.RegisterMenuText()",
                "PEPlugin.PEPluginOption", "System.String",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.PEStaticBuilder.Builder()",
                "PEPlugin.PEStaticBuilder", "PEPlugin.IPEBuilder",
                MemberKind.Property, true, true, true, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.PEStaticBuilder.Pmx()",
                "PEPlugin.PEStaticBuilder", "PEPlugin.IPXPmxBuilder",
                MemberKind.Property, true, true, true, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.PEStaticBuilder.SC()",
                "PEPlugin.PEStaticBuilder", "PEPlugin.IPEShortBuilder",
                MemberKind.Property, true, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Pmd.IPEPmd.Body()",
                "PEPlugin.Pmd.IPEPmd", "System.Collections.Generic.IList<PEPlugin.Pmd.IPEBody>",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Pmd.IPEPmd.Bone()",
                "PEPlugin.Pmd.IPEPmd", "System.Collections.Generic.IList<PEPlugin.Pmd.IPEBone>",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Pmd.IPEPmd.Clear()",
                "PEPlugin.Pmd.IPEPmd", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Pmd.IPEVertex.Bone1()",
                "PEPlugin.Pmd.IPEVertex", "System.Int32",
                MemberKind.Property, false, true, true, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Pmd.IPEVertex.Bone2()",
                "PEPlugin.Pmd.IPEVertex", "System.Int32",
                MemberKind.Property, false, true, true, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Pmd.IPEVertex.NonEdgeFlag()",
                "PEPlugin.Pmd.IPEVertex", "System.Boolean",
                MemberKind.Property, false, true, true, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Pmx.IPXBone.AppendParent()",
                "PEPlugin.Pmx.IPXBone", "PEPlugin.Pmx.IPXBone",
                MemberKind.Property, false, true, true, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Pmx.IPXHeader.Clone()",
                "PEPlugin.Pmx.IPXHeader", "System.Object",
                MemberKind.Method, false, false, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Pmx.IPXModelInfo.Clone()",
                "PEPlugin.Pmx.IPXModelInfo", "System.Object",
                MemberKind.Method, false, false, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Pmx.IPXPmx.FromFile(System.String)",
                "PEPlugin.Pmx.IPXPmx", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "path|System.String|In|false" },
            },
            new object[]
            {
                "PEPlugin.Pmx.IPXPmx.FromStream(System.IO.Stream)",
                "PEPlugin.Pmx.IPXPmx", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "s|System.IO.Stream|In|false" },
            },
            new object[]
            {
                "PEPlugin.Pmx.IPXPmx.ToStream(System.IO.Stream)",
                "PEPlugin.Pmx.IPXPmx", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "s|System.IO.Stream|In|false" },
            },
            new object[]
            {
                "PEPlugin.Pmx.IPXPmxConnector.GetCurrentState()",
                "PEPlugin.Pmx.IPXPmxConnector", "PEPlugin.Pmx.IPXPmx",
                MemberKind.Method, false, false, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.SDX.M..ctor()",
                "PEPlugin.SDX.M", "PEPlugin.SDX.M",
                MemberKind.Constructor, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.SDX.M.AddTrans(ref SlimDX.Matrix,SlimDX.Vector3)",
                "PEPlugin.SDX.M", "System.Void",
                MemberKind.Method, true, false, false, OperationDirection.Write,
                new[] { "m|SlimDX.Matrix|Ref|false", "trans|SlimDX.Vector3|In|false" },
            },
            new object[]
            {
                "PEPlugin.SDX.M.Clone()",
                "PEPlugin.SDX.M", "PEPlugin.SDX.M",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.SDX.Q..ctor()",
                "PEPlugin.SDX.Q", "PEPlugin.SDX.Q",
                MemberKind.Constructor, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.SDX.Q.Clone()",
                "PEPlugin.SDX.Q", "PEPlugin.SDX.Q",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.SDX.Q.D2R(SlimDX.Vector3)",
                "PEPlugin.SDX.Q", "SlimDX.Vector3",
                MemberKind.Method, true, false, false, OperationDirection.Write,
                new[] { "deg|SlimDX.Vector3|In|false" },
            },
            new object[]
            {
                "PEPlugin.SDX.V2..ctor()",
                "PEPlugin.SDX.V2", "PEPlugin.SDX.V2",
                MemberKind.Constructor, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.SDX.V2.Clone()",
                "PEPlugin.SDX.V2", "PEPlugin.SDX.V2",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.SDX.V2.Length()",
                "PEPlugin.SDX.V2", "System.Single",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.SDX.V3..ctor()",
                "PEPlugin.SDX.V3", "PEPlugin.SDX.V3",
                MemberKind.Constructor, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.SDX.V3.B()",
                "PEPlugin.SDX.V3", "System.Single",
                MemberKind.Property, false, true, true, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.SDX.V3.Clone()",
                "PEPlugin.SDX.V3", "PEPlugin.SDX.V3",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.SDX.V4..ctor()",
                "PEPlugin.SDX.V4", "PEPlugin.SDX.V4",
                MemberKind.Constructor, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.SDX.V4.A()",
                "PEPlugin.SDX.V4", "System.Single",
                MemberKind.Property, false, true, true, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.SDX.V4.B()",
                "PEPlugin.SDX.V4", "System.Single",
                MemberKind.Property, false, true, true, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.View.IPEPMDViewConnector.BootupVmdView()",
                "PEPlugin.View.IPEPMDViewConnector", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.View.IPEPMDViewConnector.BootupVmdView(PEPlugin.Pmd.IPEPmd,PEPlugin.Vmd.IPEVmd)",
                "PEPlugin.View.IPEPMDViewConnector", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "pmd|PEPlugin.Pmd.IPEPmd|In|false", "vmd|PEPlugin.Vmd.IPEVmd|In|false" },
            },
            new object[]
            {
                "PEPlugin.View.IPEPMDViewConnector.BootupVmdView(PEPlugin.Pmx.IPXPmx,PEPlugin.Vmd.IPEVmd)",
                "PEPlugin.View.IPEPMDViewConnector", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "pmx|PEPlugin.Pmx.IPXPmx|In|false", "vmd|PEPlugin.Vmd.IPEVmd|In|false" },
            },
            new object[]
            {
                "PEPlugin.Vmd.IPEVmd.Bone()",
                "PEPlugin.Vmd.IPEVmd", "System.Collections.Generic.IList<PEPlugin.Vmd.IPEVmdBoneKey>",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vmd.IPEVmd.Camera()",
                "PEPlugin.Vmd.IPEVmd", "System.Collections.Generic.IList<PEPlugin.Vmd.IPEVmdCameraKey>",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeBone.D()",
                "PEPlugin.Vme.IPEVmeBone", "PEPlugin.Vme.IPEVmeDirectionEventOperator",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeBone.P()",
                "PEPlugin.Vme.IPEVmeBone", "PEPlugin.Vme.IPEVmePositionEventOperator",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeBone.R()",
                "PEPlugin.Vme.IPEVmeBone", "PEPlugin.Vme.IPEVmeQuaternionValueEventOperator",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeBone.S()",
                "PEPlugin.Vme.IPEVmeBone", "PEPlugin.Vme.IPEVmeScalingEventOperator",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeBone.T()",
                "PEPlugin.Vme.IPEVmeBone", "PEPlugin.Vme.IPEVmeVectorValueEventOperator",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeBoneState.D()",
                "PEPlugin.Vme.IPEVmeBoneState", "PEPlugin.Vme.IPEVmeDirection",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeBoneState.P()",
                "PEPlugin.Vme.IPEVmeBoneState", "PEPlugin.Vme.IPEVmePosition",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeBoneState.R()",
                "PEPlugin.Vme.IPEVmeBoneState", "PEPlugin.Vme.IPEVmeQuaternionValue",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeBoneState.S()",
                "PEPlugin.Vme.IPEVmeBoneState", "PEPlugin.Vme.IPEVmeScale",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeBoneState.T()",
                "PEPlugin.Vme.IPEVmeBoneState", "PEPlugin.Vme.IPEVmeVectorValue",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeCamera.Pos()",
                "PEPlugin.Vme.IPEVmeCamera", "PEPlugin.Vme.IPEVmeCameraPosition",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeCamera.Tgt()",
                "PEPlugin.Vme.IPEVmeCamera", "PEPlugin.Vme.IPEVmeCameraPosition",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeCameraPosition.P()",
                "PEPlugin.Vme.IPEVmeCameraPosition", "PEPlugin.Vme.IPEVmePositionEventOperator",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeCameraPosition.T()",
                "PEPlugin.Vme.IPEVmeCameraPosition", "PEPlugin.Vme.IPEVmeVectorValueEventOperator",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeCameraState.Clone()",
                "PEPlugin.Vme.IPEVmeCameraState", "System.Object",
                MemberKind.Method, false, false, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeCameraState.P()",
                "PEPlugin.Vme.IPEVmeCameraState", "PEPlugin.Vme.IPEVmePosition",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeCameraState.T()",
                "PEPlugin.Vme.IPEVmeCameraState", "PEPlugin.Vme.IPEVmeVectorValue",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeDirection.Clone()",
                "PEPlugin.Vme.IPEVmeDirection", "System.Object",
                MemberKind.Method, false, false, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeLight.C()",
                "PEPlugin.Vme.IPEVmeLight", "PEPlugin.Vme.IPEVmeVectorValueEventOperator",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeLight.D()",
                "PEPlugin.Vme.IPEVmeLight", "PEPlugin.Vme.IPEVmeVectorValueEventOperator",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeLightState.C()",
                "PEPlugin.Vme.IPEVmeLightState", "PEPlugin.Vme.IPEVmeVectorValue",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeLightState.D()",
                "PEPlugin.Vme.IPEVmeLightState", "PEPlugin.Vme.IPEVmeVectorValue",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmePosition.Clone()",
                "PEPlugin.Vme.IPEVmePosition", "System.Object",
                MemberKind.Method, false, false, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeResult.Bone(System.Int32,System.Int32)",
                "PEPlugin.Vme.IPEVmeResult", "PEPlugin.Vme.IPEVmeBoneResult",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "frame|System.Int32|In|false", "boneIndex|System.Int32|In|false" },
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeResult.Camera(System.Int32)",
                "PEPlugin.Vme.IPEVmeResult", "PEPlugin.Vme.IPEVmeCameraResult",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "frame|System.Int32|In|false" },
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeResult.Light(System.Int32)",
                "PEPlugin.Vme.IPEVmeResult", "PEPlugin.Vme.IPEVmeLightResult",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "frame|System.Int32|In|false" },
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeResult.Morph(System.Int32,System.Int32)",
                "PEPlugin.Vme.IPEVmeResult", "PEPlugin.Vme.IPEVmeMorphResult",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "frame|System.Int32|In|false", "morphIndex|System.Int32|In|false" },
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeSingleValueElement.V()",
                "PEPlugin.Vme.IPEVmeSingleValueElement", "PEPlugin.Vme.IPEVmeSingleValueEventOperator",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PEPlugin.Vme.IPEVmeSingleValueState.V()",
                "PEPlugin.Vme.IPEVmeSingleValueState", "PEPlugin.Vme.IPEVmeSingleValue",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.IPXCPlugin.Description()",
                "PXCPlugin.IPXCPlugin", "System.String",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.IPXCPlugin.MenuText()",
                "PXCPlugin.IPXCPlugin", "System.String",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.IPXCPlugin.Name()",
                "PXCPlugin.IPXCPlugin", "System.String",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.IPXCPluginConnector.GetSelectedBodyIndices()",
                "PXCPlugin.IPXCPluginConnector", "System.Int32[]",
                MemberKind.Method, false, false, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.IPXCPluginConnector.GetSelectedBoneIndices()",
                "PXCPlugin.IPXCPluginConnector", "System.Int32[]",
                MemberKind.Method, false, false, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.IPXCPluginConnector.GetSelectedJointIndices()",
                "PXCPlugin.IPXCPluginConnector", "System.Int32[]",
                MemberKind.Method, false, false, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.IPXCPluginConnector.GetSelectedVertexIndices()",
                "PXCPlugin.IPXCPluginConnector", "System.Int32[]",
                MemberKind.Method, false, false, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.IPXCPluginConnector.GetVisibleMaterialIndices()",
                "PXCPlugin.IPXCPluginConnector", "System.Int32[]",
                MemberKind.Method, false, false, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.IPXCPluginConnector.SetSelectedBodyIndices(System.Int32[])",
                "PXCPlugin.IPXCPluginConnector", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "indices|System.Int32[]|In|false" },
            },
            new object[]
            {
                "PXCPlugin.IPXCPluginConnector.SetSelectedBoneIndices(System.Int32[])",
                "PXCPlugin.IPXCPluginConnector", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "indices|System.Int32[]|In|false" },
            },
            new object[]
            {
                "PXCPlugin.IPXCPluginConnector.SetSelectedJointIndices(System.Int32[])",
                "PXCPlugin.IPXCPluginConnector", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "indices|System.Int32[]|In|false" },
            },
            new object[]
            {
                "PXCPlugin.IPXCPluginConnector.SetSelectedVertexIndices(System.Int32[])",
                "PXCPlugin.IPXCPluginConnector", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "indices|System.Int32[]|In|false" },
            },
            new object[]
            {
                "PXCPlugin.IPXSystemControl.CPluginCount()",
                "PXCPlugin.IPXSystemControl", "System.Int32",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.IPXSystemControl.GetCPluginInfo(PXCPlugin.IPXCPlugin)",
                "PXCPlugin.IPXSystemControl", "PXCPlugin.PXPluginInfo",
                MemberKind.Method, false, false, false, OperationDirection.Read,
                new[] { "plugin|PXCPlugin.IPXCPlugin|In|false" },
            },
            new object[]
            {
                "PXCPlugin.IPXSystemControl.GetCPluginInfo(System.Int32)",
                "PXCPlugin.IPXSystemControl", "PXCPlugin.PXPluginInfo",
                MemberKind.Method, false, false, false, OperationDirection.Read,
                new[] { "n|System.Int32|In|false" },
            },
            new object[]
            {
                "PXCPlugin.IPXSystemControl.GetPEPluginInfo(System.Int32)",
                "PXCPlugin.IPXSystemControl", "PXCPlugin.PXPluginInfo",
                MemberKind.Method, false, false, false, OperationDirection.Read,
                new[] { "n|System.Int32|In|false" },
            },
            new object[]
            {
                "PXCPlugin.IPXSystemControl.PEPluginCount()",
                "PXCPlugin.IPXSystemControl", "System.Int32",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.IPXSystemControl.RemoveShareData(System.String)",
                "PXCPlugin.IPXSystemControl", "System.Boolean",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "key|System.String|In|false" },
            },
            new object[]
            {
                "PXCPlugin.IPXSystemControl.RunCPlugin(System.Int32)",
                "PXCPlugin.IPXSystemControl", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "n|System.Int32|In|false" },
            },
            new object[]
            {
                "PXCPlugin.IPXSystemControl.RunPEPlugin(System.Int32)",
                "PXCPlugin.IPXSystemControl", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "n|System.Int32|In|false" },
            },
            new object[]
            {
                "PXCPlugin.IPXViewControl.GetBodyVisibles()",
                "PXCPlugin.IPXViewControl", "System.Boolean[]",
                MemberKind.Method, false, false, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.IPXViewControl.GetJointVisibles()",
                "PXCPlugin.IPXViewControl", "System.Boolean[]",
                MemberKind.Method, false, false, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.IPXViewControl.SetBodyVisibles(System.Boolean[])",
                "PXCPlugin.IPXViewControl", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "v|System.Boolean[]|In|false" },
            },
            new object[]
            {
                "PXCPlugin.IPXViewControl.SetCameraParameter(PEPlugin.SDX.V3,PEPlugin.SDX.V3,PEPlugin.SDX.V3)",
                "PXCPlugin.IPXViewControl", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "target|PEPlugin.SDX.V3|In|false", "pos|PEPlugin.SDX.V3|In|false", "up|PEPlugin.SDX.V3|In|false" },
            },
            new object[]
            {
                "PXCPlugin.IPXViewControl.SetJointVisibles(System.Boolean[])",
                "PXCPlugin.IPXViewControl", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "v|System.Boolean[]|In|false" },
            },
            new object[]
            {
                "PXCPlugin.IPXViewControl.UpdateView()",
                "PXCPlugin.IPXViewControl", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.PXCBridge.GetViewAxis(PXCPlugin.IPXCPluginConnector)",
                "PXCPlugin.PXCBridge", "PEPlugin.SDX.V3[]",
                MemberKind.Method, true, false, false, OperationDirection.Read,
                new[] { "c|PXCPlugin.IPXCPluginConnector|In|false" },
            },
            new object[]
            {
                "PXCPlugin.PXCPluginClass.Description()",
                "PXCPlugin.PXCPluginClass", "System.String",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.PXCPluginClass.Dispose()",
                "PXCPlugin.PXCPluginClass", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.PXCPluginClass.InitializeLifetimeService()",
                "PXCPlugin.PXCPluginClass", "System.Object",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.PXPluginInfo..ctor()",
                "PXCPlugin.PXPluginInfo", "PXCPlugin.PXPluginInfo",
                MemberKind.Constructor, false, false, false, OperationDirection.Write,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.PXPluginInfo.AssemblyPath()",
                "PXCPlugin.PXPluginInfo", "System.String",
                MemberKind.Property, false, true, true, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.PXPluginInfo.ClassName()",
                "PXCPlugin.PXPluginInfo", "System.String",
                MemberKind.Property, false, true, true, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.PXPluginInfo.Description()",
                "PXCPlugin.PXPluginInfo", "System.String",
                MemberKind.Property, false, true, true, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.PXPluginInfo.MenuText()",
                "PXCPlugin.PXPluginInfo", "System.String",
                MemberKind.Property, false, true, true, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.PXPluginInfo.Name()",
                "PXCPlugin.PXPluginInfo", "System.String",
                MemberKind.Property, false, true, true, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.PXPluginInfo.Version()",
                "PXCPlugin.PXPluginInfo", "System.String",
                MemberKind.Property, false, true, true, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.RegisterBase.ClassNames()",
                "PXCPlugin.RegisterBase", "System.String[]",
                MemberKind.Property, false, true, false, OperationDirection.Read,
                new string[0],
            },
            new object[]
            {
                "PXCPlugin.UIModel.IPXUIModel.CreateEventListener(PXCPlugin.Event.IPXEventConnector,System.Int32[])",
                "PXCPlugin.UIModel.IPXUIModel", "PXCPlugin.Event.IPXUIModelEventListener",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "c|PXCPlugin.Event.IPXEventConnector|In|false", "materials|System.Int32[]|In|false" },
            },
            new object[]
            {
                "PXCPlugin.UIModel.IPXUIModel.SetAutoRelease(PXCPlugin.IPXCPlugin)",
                "PXCPlugin.UIModel.IPXUIModel", "System.Void",
                MemberKind.Method, false, false, false, OperationDirection.Write,
                new[] { "plugin|PXCPlugin.IPXCPlugin|In|false" },
            },
        };

        // 台帳の題材。凍結する能力に加えて、凍結してはいけない能力——値の表現を狭めるだけの
        // 記載・指す先を持たない記載・記載を持たない提供能力——も置く。値は台帳の行をそのまま使う。
        private static readonly object[][] LedgerRows =
        {
            new object[]
            {
                "CAP-001", "PMXデータ", "IPXPmxConnector.GetCurrentState",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.Model,
                "",
            },
            new object[]
            {
                "CAP-069", "システム", "IPESystemConnector.FindRegisteredPluginsFromMenuText",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "session_find_pe_plugins が同じ検索を行う。contains の真偽は逆に渡し、menuText が空文字か null なら呼ばずに0件とする",
            },
            new object[]
            {
                "CAP-072", "システム", "IPESystemConnector.SetShareObject",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.Session,
                "JSONで表現できる値に限定して提供(任意の.NETオブジェクトは対象外)",
            },
            new object[]
            {
                "CAP-073", "システム", "IPESystemConnector.GetShareObject",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.Session,
                "JSONで表現できる値に限定して提供(任意の.NETオブジェクトは対象外)",
            },
            new object[]
            {
                "CAP-114", "PmxView", "IPXPmxViewConnector.BootupVmdView",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.MotionTransform,
                "非対応件数: 1。PMX+VMD版と引数なし版を対象。契約注記: PMDを引数に取る版はレガシーのため対象外",
            },
            new object[]
            {
                "CAP-246", "Cプラグイン連携", "PXCBridge.GetViewAxis",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "view_get_view_control の viewAxis が同じ値を返す",
            },
            new object[]
            {
                "CAP-252", "Cプラグイン連携", "IPXCPluginConnector.GetSelectedVertexIndices",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "view_get_selected_vertex_indices が同じ選択を扱う",
            },
            new object[]
            {
                "CAP-253", "Cプラグイン連携", "IPXCPluginConnector.SetSelectedVertexIndices",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "view_set_selected_vertex_indices が同じ選択を扱う",
            },
            new object[]
            {
                "CAP-256", "Cプラグイン連携", "IPXCPluginConnector.GetSelectedBoneIndices",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "view_get_selected_bone_indices が同じ選択を扱う",
            },
            new object[]
            {
                "CAP-257", "Cプラグイン連携", "IPXCPluginConnector.SetSelectedBoneIndices",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "view_set_selected_bone_indices が同じ選択を扱う",
            },
            new object[]
            {
                "CAP-258", "Cプラグイン連携", "IPXCPluginConnector.GetSelectedBodyIndices",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "view_get_selected_body_indices が同じ選択を扱う",
            },
            new object[]
            {
                "CAP-259", "Cプラグイン連携", "IPXCPluginConnector.SetSelectedBodyIndices",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "view_set_selected_body_indices が同じ選択を扱う",
            },
            new object[]
            {
                "CAP-260", "Cプラグイン連携", "IPXCPluginConnector.GetSelectedJointIndices",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "view_get_selected_joint_indices が同じ選択を扱う",
            },
            new object[]
            {
                "CAP-261", "Cプラグイン連携", "IPXCPluginConnector.SetSelectedJointIndices",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "view_set_selected_joint_indices が同じ選択を扱う",
            },
            new object[]
            {
                "CAP-262", "Cプラグイン連携", "IPXCPluginConnector.GetVisibleMaterialIndices",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "view_get_checked_material_indices が同じ印を読む。一覧に項目が1つも無いときは、空を返す代わりに TOOL_NOT_APPLICABLE で拒否する",
            },
            new object[]
            {
                "CAP-263", "Cプラグイン連携", "IPXSystemControl.PEPluginCount",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "session_get_system_connector の registeredPluginCount が同じ件数を返す",
            },
            new object[]
            {
                "CAP-265", "Cプラグイン連携", "IPXSystemControl.GetPEPluginInfo",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "session_get_plugin_info が同じ項目を返す。menuText は option.registerMenuText が返す",
            },
            new object[]
            {
                "CAP-266", "Cプラグイン連携", "IPXSystemControl.RunPEPlugin",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "session_run_plugin が同じプラグインを実行する",
            },
            new object[]
            {
                "CAP-267", "Cプラグイン連携", "IPXSystemControl.CPluginCount",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "session_get_system_connector の registeredCPluginCount が同じ件数を返す",
            },
            new object[]
            {
                "CAP-269", "Cプラグイン連携", "IPXSystemControl.GetCPluginInfo",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "session_get_c_plugin_info が同じ項目を返す",
            },
            new object[]
            {
                "CAP-270", "Cプラグイン連携", "IPXSystemControl.RunCPlugin",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "session_run_c_plugin が同じプラグインを実行する",
            },
            new object[]
            {
                "CAP-275", "Cプラグイン連携", "IPXSystemControl.RemoveShareData",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "session_remove_share_object が同じ共有データを外す",
            },
            new object[]
            {
                "CAP-276", "Cプラグイン連携", "IPXViewControl.UpdateView",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "view_update_view_pmd_view_connector が同じ描き直しを行う",
            },
            new object[]
            {
                "CAP-286", "Cプラグイン連携", "IPXViewControl.SetCameraParameter",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "view_set_camera_view が同じ視点を入れて描き直す",
            },
            new object[]
            {
                "CAP-293", "Cプラグイン連携", "IPXViewControl.GetBodyVisibles",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "view_get_body_visibles が同じ表示状態を扱う",
            },
            new object[]
            {
                "CAP-294", "Cプラグイン連携", "IPXViewControl.SetBodyVisibles",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "view_set_body_visibles が同じ表示状態を扱う",
            },
            new object[]
            {
                "CAP-295", "Cプラグイン連携", "IPXViewControl.GetJointVisibles",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "view_get_joint_visibles が同じ表示状態を扱う",
            },
            new object[]
            {
                "CAP-296", "Cプラグイン連携", "IPXViewControl.SetJointVisibles",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "view_set_joint_visibles が同じ表示状態を扱う",
            },
            new object[]
            {
                "CAP-304", "Cプラグイン連携", "IPXUIModel.SetAutoRelease",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "引数のIPXCPlugin(実装拡張点・非対応)を取得経路から得られないため",
            },
            new object[]
            {
                "CAP-339", "モデルデータ型", "IPXPmx",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.Model,
                "非対応件数: 2。全公開メンバー(型単位)。契約注記: FromStream/ToStreamはファイルパス版で代替し対象外",
            },
            new object[]
            {
                "CAP-340", "モデルデータ型", "IPXHeader",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.Model,
                "非対応件数: 1。全公開メンバー(型単位)。契約注記: Clone は対象外。値は model_list_headers・model_update_headers でPMXを指して読み書きする",
            },
            new object[]
            {
                "CAP-341", "モデルデータ型", "IPXModelInfo",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.Model,
                "非対応件数: 1。全公開メンバー(型単位)。契約注記: Clone は対象外。値は model_list_model_infos・model_update_model_infos でPMXを指して読み書きする",
            },
            new object[]
            {
                "CAP-390", "VMD/VMEビルダ", "IPEBuilder.CreateVmd",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.MotionTransform,
                "非対応件数: 2。他のオーバーロードを提供。契約注記: PMDを引数に取る版はレガシーのため対象外",
            },
            new object[]
            {
                "CAP-398", "VMD/VMEビルダ", "IPEBuilder.CreateVme",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.MotionTransform,
                "非対応件数: 1。契約注記: PMDを引数に取る版はレガシーのため対象外",
            },
            new object[]
            {
                "CAP-407", "VMEデータ型", "IPEVmeSingleValueState",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.MotionTransform,
                "非対応件数: 1。V を除く全公開メンバー(型単位)",
            },
            new object[]
            {
                "CAP-408", "VMEデータ型", "IPEVmeSingleValueElement",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.MotionTransform,
                "非対応件数: 7。V を除く全公開メンバー(型単位)。契約注記: デリゲートを要するシグネチャは非対応",
            },
            new object[]
            {
                "CAP-416", "VMEデータ型", "IPEVmePosition",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.MotionTransform,
                "非対応件数: 1。Clone を除く全公開メンバー(型単位)",
            },
            new object[]
            {
                "CAP-417", "VMEデータ型", "IPEVmeDirection",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.MotionTransform,
                "非対応件数: 1。Clone を除く全公開メンバー(型単位)",
            },
            new object[]
            {
                "CAP-432", "VMEデータ型", "IPEVmeBoneState",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.MotionTransform,
                "非対応件数: 5。P・T・R・S・D を除く全公開メンバー(型単位)",
            },
            new object[]
            {
                "CAP-433", "VMEデータ型", "IPEVmeBone",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.MotionTransform,
                "非対応件数: 11。P・T・R・S・D を除く全公開メンバー(型単位)。契約注記: デリゲートを要するシグネチャは非対応",
            },
            new object[]
            {
                "CAP-434", "VMEデータ型", "IPEVmeCameraState",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.MotionTransform,
                "非対応件数: 3。Clone・P・T を除く全公開メンバー(型単位)",
            },
            new object[]
            {
                "CAP-435", "VMEデータ型", "IPEVmeCameraPosition",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.MotionTransform,
                "非対応件数: 8。P・T を除く全公開メンバー(型単位)。契約注記: デリゲートを要するシグネチャは非対応",
            },
            new object[]
            {
                "CAP-436", "VMEデータ型", "IPEVmeCamera",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.MotionTransform,
                "非対応件数: 2。Pos・Tgt を除く全公開メンバー(型単位)",
            },
            new object[]
            {
                "CAP-437", "VMEデータ型", "IPEVmeResult",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.MotionTransform,
                "非対応件数: 5。Bone・Morph・Camera・Light を除く全公開メンバー(型単位)。契約注記: PMDモデルを要するシグネチャは非対応",
            },
            new object[]
            {
                "CAP-442", "VMEデータ型", "IPEVmeLightState",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.MotionTransform,
                "非対応件数: 2。C・D を除く全公開メンバー(型単位)",
            },
            new object[]
            {
                "CAP-443", "VMEデータ型", "IPEVmeLight",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.MotionTransform,
                "非対応件数: 8。C・D を除く全公開メンバー(型単位)。契約注記: デリゲートを要するシグネチャは非対応",
            },
            new object[]
            {
                "CAP-445", "VMDデータ型", "IPEVmd",
                CapabilityTargetKind.Single, CapabilityStatus.Provided, CapabilityOwner.MotionTransform,
                "全公開メンバー(型単位)。Stream入出力メンバーはファイルパス版で代替し対象外",
            },
            new object[]
            {
                "CAP-455", "Cプラグイン連携", "PXPluginInfo",
                CapabilityTargetKind.Single, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "プラグイン情報の読み取り用データ(型単位)。これを返すツールを提供しない",
            },
            new object[]
            {
                "CAP-459", "プラグイン機構", "IPEPlugin / PEPluginClass / PEPluginOption / IPERunArgs / PECheckResult",
                CapabilityTargetKind.Group, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "プラグイン自身がホストに登録されるための実装専用API",
            },
            new object[]
            {
                "CAP-461", "ビルダ別経路", "PEStaticBuilder / IPEShortBuilder",
                CapabilityTargetKind.Group, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "IPXPmxBuilder等の提供経路と重複する短絡経路のため",
            },
            new object[]
            {
                "CAP-462", "プラグイン拡張点", "IPECheckerPlugin / IPEImportPlugin / IPEExportPlugin",
                CapabilityTargetKind.Group, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "プラグインDLL側の拡張点(MCPからの呼び出し対象ではない)",
            },
            new object[]
            {
                "CAP-463", "PMDレガシー", "PEPlugin.Pmd.* のコネクタ・データ型と IPEBuilder のPMD/X系生成",
                CapabilityTargetKind.Pattern, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "PMX系に同等機能。PMDファイル入出力はFormコネクタの能力として提供",
            },
            new object[]
            {
                "CAP-465", "Cプラグイン実装拡張点", "PXCPlugin.RegisterBase / IPXCPlugin / PXCPluginClass",
                CapabilityTargetKind.Group, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "Cプラグインを実装する側の基底クラス・エントリポイント(実装専用)",
            },
            new object[]
            {
                "CAP-466", "SDX数値型", "PEPlugin.SDX.*(M・Q・V2・V3・V4)",
                CapabilityTargetKind.Pattern, CapabilityStatus.NotSupported, CapabilityOwner.None,
                "SlimDX数値型の橋渡し型。演算メンバーはモデル状態に作用せずクライアント側で完結する数値計算のため対象外。値の受け渡し方はこの台帳では定めない",
            },
        };

        // 凍結する組の全体。能力IDの昇順、その中は行キーの昇順。
        private static readonly string[][] Expected =
        {
            new[]
            {
                "CAP-069",
                "PEPlugin.IPESystemConnector.FindRegisteredPluginsFromMenuText(System.String,System.Boolean)",
            },
            new[]
            {
                "CAP-114",
                "PEPlugin.View.IPEPMDViewConnector.BootupVmdView(PEPlugin.Pmd.IPEPmd,PEPlugin.Vmd.IPEVmd)",
            },
            new[]
            {
                "CAP-246",
                "PXCPlugin.PXCBridge.GetViewAxis(PXCPlugin.IPXCPluginConnector)",
            },
            new[]
            {
                "CAP-252",
                "PXCPlugin.IPXCPluginConnector.GetSelectedVertexIndices()",
            },
            new[]
            {
                "CAP-253",
                "PXCPlugin.IPXCPluginConnector.SetSelectedVertexIndices(System.Int32[])",
            },
            new[]
            {
                "CAP-256",
                "PXCPlugin.IPXCPluginConnector.GetSelectedBoneIndices()",
            },
            new[]
            {
                "CAP-257",
                "PXCPlugin.IPXCPluginConnector.SetSelectedBoneIndices(System.Int32[])",
            },
            new[]
            {
                "CAP-258",
                "PXCPlugin.IPXCPluginConnector.GetSelectedBodyIndices()",
            },
            new[]
            {
                "CAP-259",
                "PXCPlugin.IPXCPluginConnector.SetSelectedBodyIndices(System.Int32[])",
            },
            new[]
            {
                "CAP-260",
                "PXCPlugin.IPXCPluginConnector.GetSelectedJointIndices()",
            },
            new[]
            {
                "CAP-261",
                "PXCPlugin.IPXCPluginConnector.SetSelectedJointIndices(System.Int32[])",
            },
            new[]
            {
                "CAP-262",
                "PXCPlugin.IPXCPluginConnector.GetVisibleMaterialIndices()",
            },
            new[]
            {
                "CAP-263",
                "PXCPlugin.IPXSystemControl.PEPluginCount()",
            },
            new[]
            {
                "CAP-265",
                "PXCPlugin.IPXSystemControl.GetPEPluginInfo(System.Int32)",
            },
            new[]
            {
                "CAP-266",
                "PXCPlugin.IPXSystemControl.RunPEPlugin(System.Int32)",
            },
            new[]
            {
                "CAP-267",
                "PXCPlugin.IPXSystemControl.CPluginCount()",
            },
            new[]
            {
                "CAP-269",
                "PXCPlugin.IPXSystemControl.GetCPluginInfo(PXCPlugin.IPXCPlugin)",
                "PXCPlugin.IPXSystemControl.GetCPluginInfo(System.Int32)",
            },
            new[]
            {
                "CAP-270",
                "PXCPlugin.IPXSystemControl.RunCPlugin(System.Int32)",
            },
            new[]
            {
                "CAP-275",
                "PXCPlugin.IPXSystemControl.RemoveShareData(System.String)",
            },
            new[]
            {
                "CAP-276",
                "PXCPlugin.IPXViewControl.UpdateView()",
            },
            new[]
            {
                "CAP-286",
                "PXCPlugin.IPXViewControl.SetCameraParameter(PEPlugin.SDX.V3,PEPlugin.SDX.V3,PEPlugin.SDX.V3)",
            },
            new[]
            {
                "CAP-293",
                "PXCPlugin.IPXViewControl.GetBodyVisibles()",
            },
            new[]
            {
                "CAP-294",
                "PXCPlugin.IPXViewControl.SetBodyVisibles(System.Boolean[])",
            },
            new[]
            {
                "CAP-295",
                "PXCPlugin.IPXViewControl.GetJointVisibles()",
            },
            new[]
            {
                "CAP-296",
                "PXCPlugin.IPXViewControl.SetJointVisibles(System.Boolean[])",
            },
            new[]
            {
                "CAP-304",
                "PXCPlugin.UIModel.IPXUIModel.SetAutoRelease(PXCPlugin.IPXCPlugin)",
            },
            new[]
            {
                "CAP-339",
                "PEPlugin.Pmx.IPXPmx.FromStream(System.IO.Stream)",
                "PEPlugin.Pmx.IPXPmx.ToStream(System.IO.Stream)",
            },
            new[]
            {
                "CAP-340",
                "PEPlugin.Pmx.IPXHeader.Clone()",
            },
            new[]
            {
                "CAP-341",
                "PEPlugin.Pmx.IPXModelInfo.Clone()",
            },
            new[]
            {
                "CAP-390",
                "PEPlugin.IPEBuilder.CreateVmd(PEPlugin.Pmd.IPEPmd)",
                "PEPlugin.IPEBuilder.CreateVmd(PEPlugin.Pmd.IPEPmd,System.String)",
            },
            new[]
            {
                "CAP-398",
                "PEPlugin.IPEBuilder.CreateVme(PEPlugin.Pmd.IPEPmd)",
            },
            new[]
            {
                "CAP-407",
                "PEPlugin.Vme.IPEVmeSingleValueState.V()",
            },
            new[]
            {
                "CAP-408",
                "PEPlugin.Vme.IPEVmeSingleValueElement.V()",
            },
            new[]
            {
                "CAP-416",
                "PEPlugin.Vme.IPEVmePosition.Clone()",
            },
            new[]
            {
                "CAP-417",
                "PEPlugin.Vme.IPEVmeDirection.Clone()",
            },
            new[]
            {
                "CAP-432",
                "PEPlugin.Vme.IPEVmeBoneState.D()",
                "PEPlugin.Vme.IPEVmeBoneState.P()",
                "PEPlugin.Vme.IPEVmeBoneState.R()",
                "PEPlugin.Vme.IPEVmeBoneState.S()",
                "PEPlugin.Vme.IPEVmeBoneState.T()",
            },
            new[]
            {
                "CAP-433",
                "PEPlugin.Vme.IPEVmeBone.D()",
                "PEPlugin.Vme.IPEVmeBone.P()",
                "PEPlugin.Vme.IPEVmeBone.R()",
                "PEPlugin.Vme.IPEVmeBone.S()",
                "PEPlugin.Vme.IPEVmeBone.T()",
            },
            new[]
            {
                "CAP-434",
                "PEPlugin.Vme.IPEVmeCameraState.Clone()",
                "PEPlugin.Vme.IPEVmeCameraState.P()",
                "PEPlugin.Vme.IPEVmeCameraState.T()",
            },
            new[]
            {
                "CAP-435",
                "PEPlugin.Vme.IPEVmeCameraPosition.P()",
                "PEPlugin.Vme.IPEVmeCameraPosition.T()",
            },
            new[]
            {
                "CAP-436",
                "PEPlugin.Vme.IPEVmeCamera.Pos()",
                "PEPlugin.Vme.IPEVmeCamera.Tgt()",
            },
            new[]
            {
                "CAP-437",
                "PEPlugin.Vme.IPEVmeResult.Bone(System.Int32,System.Int32)",
                "PEPlugin.Vme.IPEVmeResult.Camera(System.Int32)",
                "PEPlugin.Vme.IPEVmeResult.Light(System.Int32)",
                "PEPlugin.Vme.IPEVmeResult.Morph(System.Int32,System.Int32)",
            },
            new[]
            {
                "CAP-442",
                "PEPlugin.Vme.IPEVmeLightState.C()",
                "PEPlugin.Vme.IPEVmeLightState.D()",
            },
            new[]
            {
                "CAP-443",
                "PEPlugin.Vme.IPEVmeLight.C()",
                "PEPlugin.Vme.IPEVmeLight.D()",
            },
            new[]
            {
                "CAP-455",
                "PXCPlugin.PXPluginInfo..ctor()",
                "PXCPlugin.PXPluginInfo.AssemblyPath()",
                "PXCPlugin.PXPluginInfo.ClassName()",
                "PXCPlugin.PXPluginInfo.Description()",
                "PXCPlugin.PXPluginInfo.MenuText()",
                "PXCPlugin.PXPluginInfo.Name()",
                "PXCPlugin.PXPluginInfo.Version()",
            },
            new[]
            {
                "CAP-459",
                "PEPlugin.IPEPlugin.Description()",
                "PEPlugin.IPEPlugin.Name()",
                "PEPlugin.IPEPlugin.Option()",
                "PEPlugin.IPERunArgs.Host()",
                "PEPlugin.IPERunArgs.IsBootup()",
                "PEPlugin.IPERunArgs.ModulePath()",
                "PEPlugin.PECheckResult.Filter()",
                "PEPlugin.PECheckResult.Text()",
                "PEPlugin.PEPluginClass.Description()",
                "PEPlugin.PEPluginClass.Dispose()",
                "PEPlugin.PEPluginClass.Name()",
                "PEPlugin.PEPluginOption.Bootup()",
                "PEPlugin.PEPluginOption.RegisterMenu()",
                "PEPlugin.PEPluginOption.RegisterMenuText()",
            },
            new[]
            {
                "CAP-461",
                "PEPlugin.IPEShortBuilder.Body()",
                "PEPlugin.IPEShortBuilder.Bone()",
                "PEPlugin.IPEShortBuilder.Expression()",
                "PEPlugin.PEStaticBuilder.Builder()",
                "PEPlugin.PEStaticBuilder.Pmx()",
                "PEPlugin.PEStaticBuilder.SC()",
            },
            new[]
            {
                "CAP-462",
                "PEPlugin.IPECheckerPlugin.CheckPmx(PEPlugin.Pmx.IPXPmx)",
                "PEPlugin.IPEExportPlugin.Caption()",
                "PEPlugin.IPEExportPlugin.Export(PEPlugin.Pmx.IPXPmx,System.String,PEPlugin.IPERunArgs)",
                "PEPlugin.IPEExportPlugin.Ext()",
                "PEPlugin.IPEImportPlugin.Caption()",
                "PEPlugin.IPEImportPlugin.Ext()",
                "PEPlugin.IPEImportPlugin.Import(System.String,PEPlugin.IPERunArgs)",
            },
            new[]
            {
                "CAP-463",
                "PEPlugin.IPEBuilder.CreatePmd()",
                "PEPlugin.IPEBuilder.CreatePmd(System.String)",
                "PEPlugin.IPEBuilder.CreateVertex()",
                "PEPlugin.IPEBuilder.CreateXPmd()",
                "PEPlugin.IPEBuilder.CreateXPmd(PEPlugin.Pmd.IPEPmd)",
                "PEPlugin.Pmd.IPEPmd.Body()",
                "PEPlugin.Pmd.IPEPmd.Bone()",
                "PEPlugin.Pmd.IPEPmd.Clear()",
                "PEPlugin.Pmd.IPEVertex.Bone1()",
                "PEPlugin.Pmd.IPEVertex.Bone2()",
                "PEPlugin.Pmd.IPEVertex.NonEdgeFlag()",
            },
            new[]
            {
                "CAP-465",
                "PXCPlugin.IPXCPlugin.Description()",
                "PXCPlugin.IPXCPlugin.MenuText()",
                "PXCPlugin.IPXCPlugin.Name()",
                "PXCPlugin.PXCPluginClass.Description()",
                "PXCPlugin.PXCPluginClass.Dispose()",
                "PXCPlugin.PXCPluginClass.InitializeLifetimeService()",
                "PXCPlugin.RegisterBase.ClassNames()",
            },
            new[]
            {
                "CAP-466",
                "PEPlugin.SDX.M..ctor()",
                "PEPlugin.SDX.M.AddTrans(ref SlimDX.Matrix,SlimDX.Vector3)",
                "PEPlugin.SDX.M.Clone()",
                "PEPlugin.SDX.Q..ctor()",
                "PEPlugin.SDX.Q.Clone()",
                "PEPlugin.SDX.Q.D2R(SlimDX.Vector3)",
                "PEPlugin.SDX.V2..ctor()",
                "PEPlugin.SDX.V2.Clone()",
                "PEPlugin.SDX.V2.Length()",
                "PEPlugin.SDX.V3..ctor()",
                "PEPlugin.SDX.V3.B()",
                "PEPlugin.SDX.V3.Clone()",
                "PEPlugin.SDX.V4..ctor()",
                "PEPlugin.SDX.V4.A()",
                "PEPlugin.SDX.V4.B()",
            },
        };

        private static IList<CapabilityRecord> Ledger()
        {
            return LedgerRows.Select(Capability).ToList();
        }

        private static CapabilityRecord Capability(object[] row)
        {
            string target = (string)row[2];
            CapabilityTargetKind kind = (CapabilityTargetKind)row[3];
            List<string> names = kind == CapabilityTargetKind.Pattern
                ? new List<string>()
                : target.Split(new[] { " / " }, StringSplitOptions.None).ToList();

            return new CapabilityRecord(
                (string)row[0],
                (string)row[1],
                target,
                kind,
                new ReadOnlyCollection<string>(names),
                (CapabilityStatus)row[4],
                (CapabilityOwner)row[5],
                (string)row[6]);
        }

        private static CapabilityRecord WithStatus(
            CapabilityRecord capability, CapabilityStatus status, string owner)
        {
            return new CapabilityRecord(
                capability.Id,
                capability.Category,
                capability.Target,
                capability.TargetKind,
                capability.TargetNames,
                status,
                (CapabilityOwner)Enum.Parse(typeof(CapabilityOwner), owner == "モデル" ? "Model" : "None"),
                capability.Remarks);
        }

        private static CapabilityRecord WithTarget(CapabilityRecord capability, string target)
        {
            return new CapabilityRecord(
                capability.Id,
                capability.Category,
                target,
                capability.TargetKind,
                capability.TargetNames,
                capability.Status,
                capability.Owner,
                capability.Remarks);
        }

        private static CapabilityRecord WithRemarks(CapabilityRecord capability, string remarks)
        {
            return new CapabilityRecord(
                capability.Id,
                capability.Category,
                capability.Target,
                capability.TargetKind,
                capability.TargetNames,
                capability.Status,
                capability.Owner,
                remarks);
        }

        private static IList<SignatureRecord> Signatures()
        {
            return SignatureRows.Select(Signature).ToList();
        }

        private static SignatureRecord Signature(object[] row)
        {
            return new SignatureRecord(
                (string)row[0],
                (string)row[1],
                (MemberKind)row[3],
                MemberName((string)row[0], (string)row[1]),
                (bool)row[4],
                0,
                new ReadOnlyCollection<ParameterRecord>(((string[])row[8]).Select(Parameter).ToList()),
                (string)row[2],
                (bool)row[5],
                (bool)row[6],
                (OperationDirection)row[7]);
        }

        private static string MemberName(string key, string declaringType)
        {
            return key.Split(':')[0].Substring(declaringType.Length + 1).Split('(')[0];
        }

        private static ParameterRecord Parameter(string text)
        {
            string[] parts = text.Split('|');
            return new ParameterRecord(
                parts[0],
                parts[1],
                (ParameterDirection)Enum.Parse(typeof(ParameterDirection), parts[2]),
                bool.Parse(parts[3]));
        }

        private static IList<FrozenExclusion> Frozen([CallerFilePath] string here = null)
        {
            return FrozenExclusionJsonReader.Read(File.ReadAllText(Path.Combine(
                Path.GetDirectoryName(here), "..", "..", "catalog", "observed", "frozen-exclusions.json")));
        }

        private static string[][] Describe(IList<ExcludedBaselineEntry> entries)
        {
            return entries
                .Select(e => new[] { e.CapabilityId }.Concat(e.Signatures).ToArray())
                .ToArray();
        }

        [Fact]
        public void FreezesSignatureSetPerCapability()
        {
            Assert.Equal(Expected, Describe(ExcludedBaselineBuilder.Build(Ledger(), Signatures(), Frozen())));
        }

        [Fact]
        public void LedgerOrderDoesNotChangeTheFrozenSet()
        {
            IList<CapabilityRecord> reversed = Ledger().Reverse().ToList();
            IList<SignatureRecord> shuffled = Signatures().Reverse().ToList();

            Assert.Equal(Expected, Describe(ExcludedBaselineBuilder.Build(reversed, shuffled, Frozen())));
        }

        [Fact]
        public void ASignatureThatTwoCapabilitiesBothPointAtThrows()
        {
            const string Shared = "PEPlugin.IPEBuilder.CreateVme(PEPlugin.Pmd.IPEPmd)";
            IList<SignatureRecord> signatures = SignatureRows
                .Select(row => string.Equals((string)row[0], Shared, StringComparison.Ordinal)
                    ? row.Select((cell, at) => at == 2 ? "PEPlugin.Pmd.IPEVme" : cell).ToArray()
                    : row)
                .Select(Signature)
                .ToList();

            InvalidOperationException error = Assert.Throws<InvalidOperationException>(
                () => ExcludedBaselineBuilder.Build(Ledger(), signatures, Frozen()));

            Assert.Contains(
                "CAP-463 の非対応記載が他の能力と重なる: " + Shared,
                error.Message,
                StringComparison.Ordinal);
        }

        [Fact]
        public void CapabilityMissingFromLedgerThrows()
        {
            IList<CapabilityRecord> ledger = Ledger().Where(c => c.Id != "CAP-459").ToList();

            Assert.Throws<InvalidOperationException>(() => ExcludedBaselineBuilder.Build(ledger, Signatures(), Frozen()));
        }

        [Fact]
        public void NameWithoutAnyTargetThrows()
        {
            IList<SignatureRecord> signatures = Signatures()
                .Where(s => s.DeclaringType != "PEPlugin.PECheckResult").ToList();

            Assert.Throws<InvalidOperationException>(() => ExcludedBaselineBuilder.Build(Ledger(), signatures, Frozen()));
        }

        [Fact]
        public void MissingNamedSignatureThrows()
        {
            IList<SignatureRecord> signatures = Signatures()
                .Where(s => s.Key != "PEPlugin.Pmx.IPXPmx.ToStream(System.IO.Stream)").ToList();

            Assert.Throws<InvalidOperationException>(() => ExcludedBaselineBuilder.Build(Ledger(), signatures, Frozen()));
        }

        [Fact]
        public void LedgerWordingDifferentFromFreezePremiseThrows()
        {
            IList<CapabilityRecord> provided = Ledger()
                .Select(c => c.Id == "CAP-459" ? WithStatus(c, CapabilityStatus.Provided, "モデル") : c)
                .ToList();
            InvalidOperationException status = Assert.Throws<InvalidOperationException>(
                () => ExcludedBaselineBuilder.Build(provided, Signatures(), Frozen()));
            Assert.Contains("CAP-459", status.Message, StringComparison.Ordinal);

            // 分類が提供の能力は、どのシグネチャを対象外とするかを備考が決めているので備考も見る。
            IList<CapabilityRecord> silent = Ledger()
                .Select(c => c.Id == "CAP-114" ? WithRemarks(c, "PMX+VMD版と引数なし版を対象") : c)
                .ToList();
            InvalidOperationException remarks = Assert.Throws<InvalidOperationException>(
                () => ExcludedBaselineBuilder.Build(silent, Signatures(), Frozen()));
            Assert.Contains("CAP-114", remarks.Message, StringComparison.Ordinal);

            // 対象の欄が変われば、同じ分類・備考でも指している先が変わる。
            IList<CapabilityRecord> moved = Ledger()
                .Select(c => c.Id == "CAP-459" ? WithTarget(c, "IPEPlugin / PEPluginClass") : c)
                .ToList();
            InvalidOperationException target = Assert.Throws<InvalidOperationException>(
                () => ExcludedBaselineBuilder.Build(moved, Signatures(), Frozen()));
            Assert.Contains("CAP-459", target.Message, StringComparison.Ordinal);
        }

        [Fact]
        public void CapabilityAppearingTwiceInLedgerThrows()
        {
            IList<CapabilityRecord> ledger = Ledger();
            ledger.Add(WithTarget(ledger.Single(c => c.Id == "CAP-459"), "IPEPlugin"));

            InvalidOperationException doubled = Assert.Throws<InvalidOperationException>(
                () => ExcludedBaselineBuilder.Build(ledger, Signatures(), Frozen()));

            Assert.Contains("CAP-459", doubled.Message, StringComparison.Ordinal);
        }

        [Fact]
        public void FailureReasonCarriesTheComparedSignatureCount()
        {
            InvalidOperationException empty = Assert.Throws<InvalidOperationException>(
                () => ExcludedBaselineBuilder.Build(Ledger(), new List<SignatureRecord>(), Frozen()));
            Assert.Contains("突き合わせたシグネチャ: 0 件", empty.Message, StringComparison.Ordinal);

            IList<CapabilityRecord> ledger = Ledger().Where(c => c.Id != "CAP-114").ToList();
            InvalidOperationException missing = Assert.Throws<InvalidOperationException>(
                () => ExcludedBaselineBuilder.Build(ledger, Signatures(), Frozen()));
            Assert.Contains(
                "突き合わせたシグネチャ: " + SignatureRows.Length.ToString(CultureInfo.InvariantCulture) + " 件",
                missing.Message,
                StringComparison.Ordinal);
        }

        [Fact]
        public void MissingLedgerOrEnumerationThrows()
        {
            Assert.Throws<ArgumentNullException>(() => ExcludedBaselineBuilder.Build(null, Signatures(), Frozen()));
            Assert.Throws<ArgumentNullException>(() => ExcludedBaselineBuilder.Build(Ledger(), null, Frozen()));
            Assert.Throws<ArgumentNullException>(() => ExcludedBaselineBuilder.Build(Ledger(), Signatures(), null));
        }
    }
}
