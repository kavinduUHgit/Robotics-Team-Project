using DeskBuddy.Commands;
using DeskBuddy.Testing;
using NUnit.Framework;

namespace DeskBuddy.Tests
{
    /// <summary>IntentParser: the labelled phrase set (typos, number words, fillers) plus edge cases.</summary>
    public class IntentParserTests
    {
        const float Threshold = 0.6f;
        static IntentTestSet.Case[] Cases => IntentTestSet.All;

        [TestCaseSource(nameof(Cases))]
        public void PhraseParses(IntentTestSet.Case c)
        {
            var i = new IntentParser(Threshold).Parse(c.Text);
            Assert.AreEqual(c.Type, i.Type, $"'{c.Text}' → {i} (normalised '{i.Normalised}')");
            if (!float.IsNaN(c.Value)) Assert.AreEqual(c.Value, i.Value, 1e-4f, $"value for '{c.Text}'");
            if (c.Target != null) Assert.AreEqual(c.Target, i.Target, $"target for '{c.Text}'");
        }

        [Test]
        public void PhraseSetHasAtLeastFortyPhrases() => Assert.GreaterOrEqual(Cases.Length, 40);

        [Test]
        public void OverridePrefixIsFlagged()
        {
            var i = new IntentParser(Threshold).Parse("override go to the centre");
            Assert.IsTrue(i.Override);
            Assert.AreEqual(CommandType.GoTo, i.Type);
        }

        [Test]
        public void LowConfidenceGivesTwoSuggestions()
        {
            var i = new IntentParser(Threshold).Parse("dunce wiggle");
            Assert.AreEqual(CommandType.Unknown, i.Type);
            Assert.LessOrEqual(i.Suggestions.Length, 2);
        }

        [TestCase("ninety", "90")]
        [TestCase("twenty five", "25")]
        [TestCase("a hundred and eighty", "180")]
        [TestCase("three sixty", "360")]
        [TestCase("What's UP?", "whats up")]
        [TestCase("20cm", "20 cm")]
        public void Normalises(string input, string expected) => Assert.AreEqual(expected, TextNormaliser.Normalise(input));
    }
}
