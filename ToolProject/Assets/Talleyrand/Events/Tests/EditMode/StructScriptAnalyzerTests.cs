// Author: Clement PERSYN

using NUnit.Framework;
using Talleyrand.Events.Editor;

namespace Talleyrand.Events.Tests.EditMode
{
    public sealed class StructScriptAnalyzerTests
    {
        [Test]
        public void Analyze_DetectsPublicReadonlyStruct_WithNamespace_AndMissingSerializable()
        {
            const string code =
@"using UnityEngine;

namespace MyGame.Combat
{
    /// <summary>Damage payload.</summary>
    public readonly struct DamageInfo
    {
        public int Amount;
    }
}";
            StructAnalysisResult result = StructScriptAnalyzer.Analyze(code);

            Assert.IsTrue(result.ContainsStruct);
            Assert.IsTrue(result.IsValidEventPayload);
            Assert.AreEqual("DamageInfo", result.StructName);
            Assert.AreEqual("MyGame.Combat", result.NamespaceName);
            Assert.AreEqual("MyGame.Combat.DamageInfo", result.FullTypeName);
            Assert.IsFalse(result.HasSerializableAttribute);
        }

        [Test]
        public void Analyze_DetectsExistingSerializableAttribute_ShortAndFullForms()
        {
            const string shortForm =
@"using System;
namespace Demo;
[Serializable]
public struct HitData { public float Force; }";

            const string fullForm =
@"namespace Demo
{
    [System.Serializable]
    public struct HealData { public int Value; }
}";
            StructAnalysisResult r1 = StructScriptAnalyzer.Analyze(shortForm);
            StructAnalysisResult r2 = StructScriptAnalyzer.Analyze(fullForm);

            Assert.IsTrue(r1.HasSerializableAttribute);
            Assert.AreEqual("Demo.HitData", r1.FullTypeName);
            Assert.IsTrue(r2.HasSerializableAttribute);
            Assert.AreEqual("Demo.HealData", r2.FullTypeName);
        }

        [Test]
        public void Analyze_IgnoresCommentedOutStructDeclarations()
        {
            const string code =
@"// public struct CommentedStruct { }
/*
public struct BlockCommentStruct { }
*/
public class RegularMonoBehaviour { }";

            StructAnalysisResult result = StructScriptAnalyzer.Analyze(code);
            Assert.IsFalse(result.ContainsStruct);
        }

        [Test]
        public void Analyze_FlagsNonPublicGenericOrRefStructsAsInvalidPayloads()
        {
            StructAnalysisResult internalStruct = StructScriptAnalyzer.Analyze("internal struct SecretData { }");
            StructAnalysisResult genericStruct = StructScriptAnalyzer.Analyze("public struct Wrapper<T> { }");
            StructAnalysisResult refStruct = StructScriptAnalyzer.Analyze("public ref struct StackSpanData { }");

            Assert.IsTrue(internalStruct.ContainsStruct);
            Assert.IsFalse(internalStruct.IsPublic);
            Assert.IsFalse(internalStruct.IsValidEventPayload);

            Assert.IsTrue(genericStruct.IsGeneric);
            Assert.IsFalse(genericStruct.IsValidEventPayload);

            Assert.IsTrue(refStruct.IsRefStruct);
            Assert.IsFalse(refStruct.IsValidEventPayload);
        }

        [Test]
        public void InjectSerializableAttribute_InsertsBelowXmlSummary_WithMatchingIndentationAndNewlines()
        {
            const string source =
                "namespace MyGame\r\n" +
                "{\r\n" +
                "    /// <summary>Doc comment.</summary>\r\n" +
                "    public struct LootPayload\r\n" +
                "    {\r\n" +
                "        public int Gold;\r\n" +
                "    }\r\n" +
                "}\r\n";

            StructAnalysisResult analysis = StructScriptAnalyzer.Analyze(source);
            Assert.IsFalse(analysis.HasSerializableAttribute);

            string patched = StructScriptAnalyzer.InjectSerializableAttribute(source, in analysis);

            const string expected =
                "namespace MyGame\r\n" +
                "{\r\n" +
                "    /// <summary>Doc comment.</summary>\r\n" +
                "    [System.Serializable]\r\n" +
                "    public struct LootPayload\r\n" +
                "    {\r\n" +
                "        public int Gold;\r\n" +
                "    }\r\n" +
                "}\r\n";

            Assert.AreEqual(expected, patched);

            // Une seconde analyse confirme que [System.Serializable] est maintenant reconnu
            StructAnalysisResult reanalyzed = StructScriptAnalyzer.Analyze(patched);
            Assert.IsTrue(reanalyzed.HasSerializableAttribute);
        }
    }
}
