using Google.Protobuf;
using Google.Protobuf.Reflection;
using Grpc.Core;

namespace DWIS.Blackboard.Contracts.Grpc.Tests;

/// <summary>The service of specification 3.3 as the proto file defines it: its calls, and the stubs the package generates.</summary>
public sealed class ServiceShapeTests
{
    [Fact]
    public void The_service_has_the_calls_of_the_specification()
    {
        var service = Semantic.Descriptor;
        service.FullName.Should().Be("dwis.blackboard.semantic.v1.Semantic");
        service.Methods.Select(m => m.Name).Should().Equal(
            "PrepareManifest", "CommitManifest", "AbortManifest", "RemoveManifest", "ListManifests",
            "Query", "GetResources", "RegisterQuery", "UnregisterQuery", "ReleaseOwner", "WatchQueries", "GetVocabulary");
        var watch = service.FindMethodByName("WatchQueries");
        watch.IsServerStreaming.Should().BeTrue("one stream per real-time process carries the diffs");
        watch.IsClientStreaming.Should().BeFalse();
        service.Methods.Where(m => m.Name != "WatchQueries").Should().OnlyContain(m => !m.IsServerStreaming && !m.IsClientStreaming);
    }

    [Fact]
    public void The_messages_carry_the_typed_fields_the_real_time_process_acts_on()
    {
        FieldNames(PrepareResult.Descriptor).Should().Equal("manifest", "accepted", "report_json", "variables", "content_hash", "already_live");
        FieldNames(CommitRequest.Descriptor).Should().Equal("manifest", "endpoints");
        FieldNames(VariableEndpoint.Descriptor).Should().Equal("variable_id", "endpoint_url", "namespace_uri", "node_id");
        FieldNames(ProvidedVariable.Descriptor).Should().Equal("variable_id", "data_type", "rank", "dimensions", "initial_value", "validity_variable_id");
        FieldNames(QueryDiff.Descriptor).Should().Equal("query_id", "variables", "added", "removed", "at", "ordered");
        FieldNames(ManifestSummary.Descriptor).Should().Contain(["manifest", "variables", "endpoints"], "the rebuild after a restart needs them (R-SEM-7)");
    }

    [Fact]
    public void An_ordered_query_says_so_in_its_snapshot_and_a_change_of_order_travels_as_the_full_order()
    {
        // Decision D-92, additive (D-48): new field numbers, so a process built before them still talks to the service.
        FieldNames(QuerySnapshot.Descriptor).Should().Equal("query_id", "variables", "rows", "ordered");
        QuerySnapshot.Descriptor.FindFieldByName("ordered").FieldNumber.Should().Be(4);
        QueryDiff.Descriptor.FindFieldByName("ordered").FieldNumber.Should().Be(6);
        QueryDiff.Descriptor.FindFieldByName("ordered").IsRepeated.Should().BeTrue("the full order is a list of rows; empty means the order did not move");
        new QuerySnapshot { QueryId = 1 }.Ordered.Should().BeFalse("a query without ORDER BY is the default");
        new QueryDiff { QueryId = 1 }.Ordered.Should().BeEmpty();
    }

    [Fact]
    public void A_registration_names_its_watcher_and_a_fresh_stream_releases_the_watchers_owners()
    {
        // Decision D-61, additive (D-48): the fields are new numbers, so a client without them still talks to the service.
        FieldNames(RegisterRequest.Descriptor).Should().Equal("query", "owner", "watcher");
        RegisterRequest.Descriptor.FindFieldByName("watcher").FieldNumber.Should().Be(3);
        FieldNames(WatchRequest.Descriptor).Should().Equal("watcher", "fresh");
        WatchRequest.Descriptor.FindFieldByName("fresh").FieldNumber.Should().Be(2);
        new RegisterRequest { Query = "q", Owner = "o" }.Watcher.Should().BeEmpty("a registration outside a watcher carries no watcher");
        new WatchRequest { Watcher = "rig-1" }.Fresh.Should().BeFalse("a stream resumed after a drop keeps the registrations");
    }

    [Fact]
    public void A_prepare_and_a_removal_carry_their_caller()
    {
        // Decision D-82 (T-SEC-3), additive (D-48): a new field number on the prepare; the removal's request has the wire
        // shape of a ManifestRef plus the caller, so a process still sending a ManifestRef is read with an empty caller.
        FieldNames(PrepareRequest.Descriptor).Should().Equal("manifest_json", "origin", "caller");
        PrepareRequest.Descriptor.FindFieldByName("caller").FieldNumber.Should().Be(3);
        FieldNames(RemoveRequest.Descriptor).Should().Equal("provider", "name", "caller");
        FieldNames(ManifestRef.Descriptor).Should().Equal("provider", "name");
        Semantic.Descriptor.FindMethodByName("RemoveManifest").InputType.Should().Be(RemoveRequest.Descriptor);
        new PrepareRequest { ManifestJson = "{}" }.Caller.Should().BeEmpty("the HTTP API in the lab and the hub send no caller");
        var fromOldProcess = new ManifestRef { Provider = "SmartConnect", Name = "rig-signals" }.ToByteArray();
        var read = RemoveRequest.Parser.ParseFrom(fromOldProcess);
        read.Provider.Should().Be("SmartConnect");
        read.Name.Should().Be("rig-signals");
        read.Caller.Should().BeEmpty();
    }

    [Fact]
    public void A_server_and_a_client_are_generated()
    {
        // A server derives from the base class and overrides the calls it implements.
        typeof(TestServer).Should().BeDerivedFrom<Semantic.SemanticBase>();
        // A client has one method per call, the streaming one returning a server-streaming call.
        typeof(Semantic.SemanticClient).GetMethod("PrepareManifestAsync", [typeof(PrepareRequest), typeof(CallOptions)]).Should().NotBeNull();
        typeof(Semantic.SemanticClient).GetMethod("WatchQueries", [typeof(WatchRequest), typeof(CallOptions)])!
            .ReturnType.Should().Be(typeof(AsyncServerStreamingCall<QueryDiff>));
        // The binding of a server implementation produces the service definition the host registers.
        Semantic.BindService(new TestServer()).Should().NotBeNull();
    }

    private static List<string> FieldNames(MessageDescriptor descriptor) => descriptor.Fields.InFieldNumberOrder().Select(f => f.Name).ToList();

    private sealed class TestServer : Semantic.SemanticBase
    {
        public override Task<VocabularyInfo> GetVocabulary(Google.Protobuf.WellKnownTypes.Empty request, ServerCallContext context) =>
            Task.FromResult(new VocabularyInfo { Version = "test", Loaded = true });
    }
}
