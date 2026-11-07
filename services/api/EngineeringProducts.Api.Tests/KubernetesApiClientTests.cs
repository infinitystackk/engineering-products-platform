using System.Net;
using System.Net.Http.Json;
using System.Text;
using EngineeringProducts.Api.Kubernetes.Application;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class KubernetesApiClientTests
{
    [Fact]
    public async Task Test_connection_uses_bearer_auth_and_reads_cluster_version()
    {
        var handler = new StubHandler(request =>
        {
            Assert.Equal("/version", request.RequestUri!.AbsolutePath);
            Assert.Equal("Bearer test-service-account-token", request.Headers.Authorization?.ToString());
            return Json(HttpStatusCode.OK, """{"gitVersion":"v1.31.4","platform":"linux/amd64"}""");
        });
        using var http = new HttpClient(handler);
        var client = CreateClient(http);

        var version = await client.TestConnectionAsync(
            new Uri("https://cluster.example.test:6443"), "test-service-account-token", CancellationToken.None);

        Assert.Equal("v1.31.4", version.GitVersion);
        Assert.Equal("linux/amd64", version.Platform);
    }

    [Fact]
    public async Task Inventory_reads_and_normalizes_namespaces_nodes_pods_and_deployments()
    {
        var handler = new StubHandler(request => request.RequestUri!.AbsolutePath switch
        {
            "/version" => Json(HttpStatusCode.OK, """{"gitVersion":"v1.31.4","platform":"linux/amd64"}"""),
            "/api/v1/namespaces" => Json(HttpStatusCode.OK, """{"items":[{"metadata":{"name":"default"},"status":{"phase":"Active"}}]}"""),
            "/api/v1/nodes" => Json(HttpStatusCode.OK, """{"items":[{"metadata":{"name":"node-1"},"status":{"conditions":[{"type":"Ready","status":"True"}],"nodeInfo":{"kubeletVersion":"v1.31.4"}}}]}"""),
            "/api/v1/pods" => Json(HttpStatusCode.OK, """{"items":[{"metadata":{"name":"api-1","namespace":"default"},"status":{"phase":"Running"}}]}"""),
            "/apis/apps/v1/deployments" => Json(HttpStatusCode.OK, """{"items":[{"metadata":{"name":"api","namespace":"default"},"spec":{"replicas":2},"status":{"readyReplicas":1}}]}"""),
            _ => Json(HttpStatusCode.NotFound, "{}")
        });
        using var http = new HttpClient(handler);
        var client = CreateClient(http);

        var result = await client.GetInventoryAsync(
            new Uri("https://cluster.example.test:6443"), "test-token", CancellationToken.None);

        Assert.Equal("v1.31.4", result.Version.GitVersion);
        Assert.Equal("default", Assert.Single(result.Namespaces).Name);
        Assert.True(Assert.Single(result.Nodes).Ready);
        Assert.Equal("Running", Assert.Single(result.Pods).Phase);
        var deployment = Assert.Single(result.Deployments);
        Assert.Equal(2, deployment.Replicas);
        Assert.Equal(1, deployment.ReadyReplicas);
    }

    [Fact]
    public void Endpoint_must_be_https_and_operator_allowlisted()
    {
        using var http = new HttpClient(new StubHandler(_ => Json(HttpStatusCode.OK, "{}")));
        var client = CreateClient(http);

        Assert.True(client.IsEndpointAllowed(new Uri("https://cluster.example.test:6443")));
        Assert.False(client.IsEndpointAllowed(new Uri("http://cluster.example.test:6443")));
        Assert.False(client.IsEndpointAllowed(new Uri("https://unlisted.example.test:6443")));
        Assert.False(client.IsEndpointAllowed(new Uri("https://user@cluster.example.test:6443")));
    }

    private static KubernetesApiClient CreateClient(HttpClient http)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Kubernetes:AllowedHosts:0"] = "cluster.example.test" }).Build();
        return new KubernetesApiClient(http, configuration);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(handler(request));
    }
}
