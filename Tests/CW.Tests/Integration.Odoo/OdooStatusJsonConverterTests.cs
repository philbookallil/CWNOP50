using System.Text.Json;
using System.Text.Json.Serialization;
using AwesomeAssertions;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// The lenient converters of the status answer, one value shape at a time: nothing they read may throw.
/// </summary>
[TestFixture]
public class OdooStatusJsonConverterTests
{
    #region Utilities

    private class Holder
    {
        [JsonPropertyName("text")]
        [JsonConverter(typeof(OdooTextJsonConverter))]
        public string? Text { get; set; } = "unset";

        [JsonPropertyName("number")]
        [JsonConverter(typeof(OdooNumberJsonConverter))]
        public decimal? Number { get; set; } = -1;

        [JsonPropertyName("texts")]
        [JsonConverter(typeof(OdooListJsonConverterFactory))]
        public List<string> Texts { get; set; } = new() { "unset" };

        [JsonPropertyName("objects")]
        [JsonConverter(typeof(OdooListJsonConverterFactory))]
        public List<Inner> Objects { get; set; } = new();

        [JsonPropertyName("object")]
        [JsonConverter(typeof(OdooObjectJsonConverter<Inner>))]
        public Inner? Object { get; set; } = new() { Name = "unset" };
    }

    private class Inner
    {
        [JsonPropertyName("name")]
        [JsonConverter(typeof(OdooTextJsonConverter))]
        public string? Name { get; set; }
    }

    private static Holder Read(string field, string value) =>
        JsonSerializer.Deserialize<Holder>($"{{\"{field}\":{value},\"after\":1}}")!;

    #endregion

    [TestCase("\"abc\"", "abc")]
    [TestCase("12", "12")]
    [TestCase("12.50", "12.50")]
    [TestCase("false", null)]
    [TestCase("true", null)]
    [TestCase("null", null)]
    [TestCase("{\"a\":[1,2]}", null)]
    [TestCase("[\"a\",{}]", null)]
    public void Text_reads_a_string_or_a_number_and_anything_else_as_null(string value, string? expected)
    {
        Read("text", value).Text.Should().Be(expected);
    }

    [TestCase("1.5", 1.5)]
    [TestCase("\"2.25\"", 2.25)]
    [TestCase("\"abc\"", null)]
    [TestCase("false", null)]
    [TestCase("true", null)]
    [TestCase("null", null)]
    [TestCase("{\"a\":1}", null)]
    [TestCase("[1]", null)]
    public void Number_reads_a_number_or_a_numeric_string_and_anything_else_as_null(string value, double? expected)
    {
        Read("number", value).Number.Should().Be(expected is double number ? (decimal)number : null);
    }

    [TestCase("[\"a\",false,7,null,\"\",{\"x\":1},[2],\"b\"]", new[] { "a", "7", "b" })]
    [TestCase("false", new string[0])]
    [TestCase("null", new string[0])]
    [TestCase("\"a\"", new string[0])]
    [TestCase("{\"a\":\"b\"}", new string[0])]
    public void A_list_of_texts_keeps_its_readable_texts_and_anything_not_a_list_is_empty(string value, string[] expected)
    {
        Read("texts", value).Texts.Should().Equal(expected);
    }

    [Test]
    public void A_list_of_objects_keeps_its_objects_and_skips_anything_else()
    {
        Read("objects", "[{\"name\":\"a\"},false,3,\"x\",[{\"name\":\"nested\"}],{\"name\":\"b\"}]").Objects
            .Select(inner => inner.Name).Should().Equal("a", "b");
        Read("objects", "false").Objects.Should().BeEmpty();
        Read("objects", "{\"name\":\"a\"}").Objects.Should().BeEmpty();
    }

    [TestCase("{\"name\":\"a\"}", "a")]
    [TestCase("false", null)]
    [TestCase("null", null)]
    [TestCase("\"14 Hill St\"", null)]
    [TestCase("[{\"name\":\"a\"}]", null)]
    public void An_object_reads_only_from_an_object(string value, string? expectedName)
    {
        var inner = Read("object", value).Object;

        (inner?.Name).Should().Be(expectedName);
        if (expectedName == null)
            inner.Should().BeNull();
    }
}
