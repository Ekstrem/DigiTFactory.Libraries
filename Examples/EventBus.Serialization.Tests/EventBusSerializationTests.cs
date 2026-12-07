using System.Reflection;
using System.Text.Json;
using DigiTFactory.Libraries.SeedWorks.Definition;
using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using Xunit;

namespace DigiTFactory.Libraries.EventBus.Serialization.Tests;

#region Value Objects

public sealed class StringVo : IValueObject
{
    public string Simple { get; init; } = string.Empty;
    public string Cyrillic { get; init; } = string.Empty;
    public string Emoji { get; init; } = string.Empty;
}

public sealed class Int64Vo : IValueObject
{
    public long Small { get; init; }
    public long Large { get; init; }
    public long? Nullable { get; init; }
}

public sealed class BoolVo : IValueObject
{
    public bool FlagTrue { get; init; }
    public bool FlagFalse { get; init; }
}

public sealed class GuidVo : IValueObject
{
    public Guid Id { get; init; }
    public Guid? OptionalId { get; init; }
}

public sealed class NestedChild : IValueObject
{
    public string Name { get; init; } = string.Empty;
    public int Depth { get; init; }
}

public sealed class CollectionVo : IValueObject
{
    public List<string> Items { get; init; } = new();
    public NestedChild? Child { get; init; }
}

public sealed class DictionaryVo : IValueObject
{
    public Dictionary<string, string> Map { get; init; } = new();
}

#endregion

#region Test Context

public sealed class SerializationTestContext : IBoundedContext { }

public sealed class TestContextDescription : IBoundedContextDescription
{
    public string ContextName => "TestBc";
    public int MicroserviceVersion => 1;
}

#endregion

public sealed class EventBusSerializationTests
{
    private static readonly Assembly KafkaAssembly = Assembly.Load("DigiTFactory.Libraries.EventBus.Kafka");
    private static readonly Assembly PostgresAssembly = Assembly.Load("DigiTFactory.Libraries.EventBus.Postgres");

    private static readonly Type KafkaSerializer = KafkaAssembly.GetType(
        "DigiTFactory.Libraries.EventBus.Kafka.DomainEventSerializer", true)!;
    private static readonly Type PostgresSerializer = PostgresAssembly.GetType(
        "DigiTFactory.Libraries.EventBus.Postgres.DomainEventSerializer", true)!;

    private static IDomainEvent<SerializationTestContext> BuildDomainEvent(
        IDictionary<string, IValueObject> changedValues,
        DomainOperationResultEnum result = DomainOperationResultEnum.WithWarnings,
        string reason = "test reason")
    {
        var command = CommandToAggregate.Commit(
            Guid.Parse("20000000-0000-0000-0000-000000000002"),
            "TestCommand", "test-subject", 50L);

        return new DomainEvent<SerializationTestContext>(
            Guid.Parse("10000000-0000-0000-0000-000000000001"),
            42L,
            command,
            changedValues,
            new TestContextDescription(),
            result,
            reason);
    }

    private static IDictionary<string, IValueObject> BuildFullVos()
    {
        return new Dictionary<string, IValueObject>
        {
            ["StringVo"] = new StringVo
            {
                Simple = "hello",
                Cyrillic = "Привет, мир!",
                Emoji = "😀🚀🔥"
            },
            ["Int64Vo"] = new Int64Vo
            {
                Small = 42,
                Large = 9_223_372_036_854_775_807L,
                Nullable = null
            },
            ["BoolVo"] = new BoolVo
            {
                FlagTrue = true,
                FlagFalse = false
            },
            ["GuidVo"] = new GuidVo
            {
                Id = Guid.Parse("a1a1a1a1-b2b2-c3c3-d4d4-e5e5e5e5e5e5"),
                OptionalId = null
            },
            ["CollectionVo"] = new CollectionVo
            {
                Items = new List<string> { "one", "two", "three" },
                Child = new NestedChild { Name = "inner", Depth = 7 }
            },
            ["DictionaryVo"] = new DictionaryVo
            {
                Map = new Dictionary<string, string>
                {
                    ["key1"] = "value1",
                    ["ключ2"] = "значение2"
                }
            }
        };
    }

    #region Reflection helpers

    private static string CallKafkaSerialize(IDomainEvent<SerializationTestContext> domainEvent)
    {
        var method = KafkaSerializer.GetMethod("Serialize",
            BindingFlags.Static | BindingFlags.Public)!
            .MakeGenericMethod(typeof(SerializationTestContext));
        return (string)method.Invoke(null, new object[] { domainEvent })!;
    }

    private static object CallKafkaDeserialize(string json)
    {
        var method = KafkaSerializer.GetMethod("Deserialize",
            BindingFlags.Static | BindingFlags.Public)!;
        return method.Invoke(null, new object[] { json })!;
    }

    private static object CallPostgresToEnvelope(IDomainEvent<SerializationTestContext> domainEvent)
    {
        var method = PostgresSerializer.GetMethod("ToEnvelope",
            BindingFlags.Static | BindingFlags.Public)!
            .MakeGenericMethod(typeof(SerializationTestContext));
        return method.Invoke(null, new object[] { domainEvent })!;
    }

    private static T GetProperty<T>(object obj, string name)
    {
        return (T)obj.GetType().GetProperty(name)!.GetValue(obj)!;
    }

    #endregion

    #region Shared assertions

    private static void AssertEnvelopeFields(JsonElement root)
    {
        Assert.Equal("10000000-0000-0000-0000-000000000001",
            root.GetProperty("aggregateId").GetString());
        Assert.Equal(42, root.GetProperty("version").GetInt64());
        Assert.Equal("20000000-0000-0000-0000-000000000002",
            root.GetProperty("correlationToken").GetString());
        Assert.Equal(50, root.GetProperty("commandVersion").GetInt64());
        Assert.Equal("WithWarnings", root.GetProperty("result").GetString());
        Assert.Equal("test reason", root.GetProperty("reason").GetString());
    }

    private static void AssertVoPayload(JsonElement payload)
    {
        // StringVo — every field is non-empty
        var sv = payload.GetProperty("StringVo");
        Assert.Equal("hello", sv.GetProperty("simple").GetString());
        Assert.Equal("Привет, мир!", sv.GetProperty("cyrillic").GetString());
        Assert.Equal("😀🚀🔥", sv.GetProperty("emoji").GetString());

        // Int64Vo — large value survives
        var iv = payload.GetProperty("Int64Vo");
        Assert.Equal(42, iv.GetProperty("small").GetInt64());
        Assert.Equal(9_223_372_036_854_775_807L, iv.GetProperty("large").GetInt64());
        Assert.True(iv.GetProperty("nullable").ValueKind == JsonValueKind.Null);

        // BoolVo — both values correct
        var bv = payload.GetProperty("BoolVo");
        Assert.True(bv.GetProperty("flagTrue").GetBoolean());
        Assert.False(bv.GetProperty("flagFalse").GetBoolean());

        // GuidVo — values correct, nullable null
        var gv = payload.GetProperty("GuidVo");
        Assert.Equal("a1a1a1a1-b2b2-c3c3-d4d4-e5e5e5e5e5e5", gv.GetProperty("id").GetString());
        Assert.True(gv.GetProperty("optionalId").ValueKind == JsonValueKind.Null);

        // CollectionVo — list and nested child
        var cv = payload.GetProperty("CollectionVo");
        var items = cv.GetProperty("items").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.Equal(new[] { "one", "two", "three" }, items);
        var child = cv.GetProperty("child");
        Assert.Equal("inner", child.GetProperty("name").GetString());
        Assert.Equal(7, child.GetProperty("depth").GetInt32());

        // DictionaryVo — Cyrillic key survives
        var dv = payload.GetProperty("DictionaryVo");
        var map = dv.GetProperty("map");
        Assert.Equal("value1", map.GetProperty("key1").GetString());
        Assert.Equal("значение2", map.GetProperty("ключ2").GetString());
    }

    private static void AssertNoEmptyVoPayload(JsonElement payload)
    {
        foreach (var entry in payload.EnumerateObject())
        {
            if (entry.Value.ValueKind == JsonValueKind.Object
                && !entry.Value.EnumerateObject().Any())
            {
                Assert.Fail($"VO '{entry.Name}' should not be empty {{}}");
            }
        }
    }

    #endregion

    [Fact]
    public void KafkaSerialize_FullVos_PreservesAllPayloadFields()
    {
        var domainEvent = BuildDomainEvent(BuildFullVos());
        var json = CallKafkaSerialize(domainEvent);

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        AssertEnvelopeFields(root);

        var voJson = root.GetProperty("changedValueObjectsJson").GetString()!;
        using var voDoc = JsonDocument.Parse(voJson);
        AssertVoPayload(voDoc.RootElement);
        AssertNoEmptyVoPayload(voDoc.RootElement);
    }

    [Fact]
    public void PostgresToEnvelope_FullVos_PreservesAllPayloadFields()
    {
        var domainEvent = BuildDomainEvent(BuildFullVos());
        var envelope = CallPostgresToEnvelope(domainEvent);

        Assert.Equal(
            Guid.Parse("10000000-0000-0000-0000-000000000001"),
            GetProperty<Guid>(envelope, "AggregateId"));
        Assert.Equal(42L, GetProperty<long>(envelope, "Version"));
        Assert.Equal(50L, GetProperty<long>(envelope, "CommandVersion"));
        Assert.Equal("WithWarnings", GetProperty<string>(envelope, "Result"));
        Assert.Equal("test reason", GetProperty<string>(envelope, "Reason"));

        var voJson = GetProperty<string>(envelope, "ChangedValueObjectsJson");
        using var voDoc = JsonDocument.Parse(voJson);
        AssertVoPayload(voDoc.RootElement);
        AssertNoEmptyVoPayload(voDoc.RootElement);
    }

    [Fact]
    public void KafkaRoundtrip_PreservesEnvelopeAndPayload()
    {
        var domainEvent = BuildDomainEvent(BuildFullVos());
        var json = CallKafkaSerialize(domainEvent);
        var envelope = CallKafkaDeserialize(json);

        Assert.Equal(
            Guid.Parse("10000000-0000-0000-0000-000000000001"),
            GetProperty<Guid>(envelope, "AggregateId"));
        Assert.Equal(42L, GetProperty<long>(envelope, "Version"));
        Assert.Equal(50L, GetProperty<long>(envelope, "CommandVersion"));
        Assert.Equal("WithWarnings", GetProperty<string>(envelope, "Result"));

        var voJson = GetProperty<string>(envelope, "ChangedValueObjectsJson");
        using var voDoc = JsonDocument.Parse(voJson);
        AssertVoPayload(voDoc.RootElement);
    }

    [Fact]
    public void EmptyVoDictionary_ProducesEmptyJsonObject()
    {
        var domainEvent = BuildDomainEvent(
            new Dictionary<string, IValueObject>(),
            DomainOperationResultEnum.Success,
            string.Empty);

        var json = CallKafkaSerialize(domainEvent);
        using var doc = JsonDocument.Parse(json);
        var voJson = doc.RootElement.GetProperty("changedValueObjectsJson").GetString()!;
        Assert.Equal("{}", voJson);
    }

    [Fact]
    public void KafkaDeserialize_MalformedJson_Throws()
    {
        Assert.Throws<TargetInvocationException>(() =>
            CallKafkaDeserialize("not json"));
    }

    [Fact]
    public void KafkaSerialize_CamelCasesOuterEnvelope()
    {
        var domainEvent = BuildDomainEvent(BuildFullVos());
        var json = CallKafkaSerialize(domainEvent);

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Throws<KeyNotFoundException>(() => root.GetProperty("AggregateId"));
        Assert.Throws<KeyNotFoundException>(() => root.GetProperty("CommandVersion"));
        Assert.True(root.TryGetProperty("aggregateId", out _));
        Assert.True(root.TryGetProperty("commandVersion", out _));
    }
}