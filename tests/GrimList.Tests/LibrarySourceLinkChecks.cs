using System.Net;
using GrimList.Application;
using GrimList.Core;
using GrimList.Platform.Windows;

internal static class LibrarySourceLinkChecks
{
    public static void Run(Action<string, Action> test, string root)
    {
        test("A direct source URL follows a GitHub asset redirect and stays in the reviewed import flow", () =>
        {
            using var store = WindowsServices.OpenStore(Path.Combine(root, "url-source"));
            var workflow = new LibraryWorkflow(store);
            var source = new SourceInfo("Fixture library", "1", "", "https://example.test", Edition: "11");
            var dataset = new Dataset(source, [new("Example", "Test unit", [new(1, 100)])]);
            using var client = new HttpClient(new Handler(uri => uri.Host == "github.com"
                ? new(HttpStatusCode.Redirect) { Headers = { Location = new("https://release-assets.githubusercontent.com/payload") } }
                : new(HttpStatusCode.OK) { Content = new StringContent(DataJson.Write(dataset)) }));
            var incoming = workflow.DownloadSourceLinkAsync(client, "https://github.com/example/project/releases/download/v1/library.json",
                "11", null, default).GetAwaiter().GetResult();
            Check(incoming.Dataset.Units.Single().Name == "Test unit" && store.LoadDataset() == null);
            var preview = workflow.Prepare(incoming.Dataset, ImportLayer.Combined);
            Check(preview.CanApply && store.LoadDataset() == null);
            workflow.Apply(preview);
            Check(store.LoadDataset()!.Units.Single().Options.Single().Points == 100);
        });

        test("The URL importer recognizes Wahapedia links and rejects redirects outside the chosen source", () =>
        {
            var export = LibrarySourceLinks.WahapediaExport(new("https://www.wahapedia.ru/wh40k11ed/the-rules/data-export/"));
            Check(export?.AbsoluteUri == "https://www.wahapedia.ru/wh40k11ed/");
            Check(LibrarySourceLinks.WahapediaExport(new("https://wahapedia.ru/wh40k10ed/the-rules/data-export/")) == null);
            Reject(() => LibrarySourceLinks.ReadHttps("http://example.test/library.json"));
            Reject(() => LibrarySourceLinks.ReadHttps("https://name:password@example.test/library.json"));
            Reject(() => LibrarySourceLinks.DocumentName(new("https://github.com/owner/source")));
            var requests = 0;
            using var client = new HttpClient(new Handler(_ =>
            {
                requests++;
                return new(HttpStatusCode.Redirect) { Headers = { Location = new("https://other.example.test/library.json") } };
            }));
            Reject(() => LibrarySourceLinks.DownloadAsync(client, new("https://example.test/library.json"), 256, default,
                allowFileRedirects: true).GetAwaiter().GetResult());
            Check(requests == 1);
        });

        test("Included stratagem export previews against the installed catalogue without an HTTP request", () =>
        {
            var source = new SourceInfo("Fixture library", "1", "", "https://example.test", Edition: "11");
            var catalogue = new Dataset(source, [new("Adeptus Custodes", "Fixture Guard", [new(1, 100)])],
                Detachments: [new("Adeptus Custodes", "Lions of the Emperor", Cost: "1 DP", Id: "lions", FactionId: "custodes")]);
            using var store = WindowsServices.OpenStore(Path.Combine(root, "included-stratagems"));
            store.ApplyImport(catalogue);
            var workflow = new LibraryWorkflow(store);
            var revision = store.LibraryRevision();
            var incoming = workflow.ReadIncludedStratagemsAsync().GetAwaiter().GetResult();
            var pack = incoming.Dataset.RulesPacks!.Single();
            Check(pack.Source.Version == "2026-12-25 11:57:40" && pack.Cards.Count == 13
                && incoming.Warnings.Any(warning => warning.Contains("No download was performed")));
            var preview = workflow.Prepare(incoming.Dataset, ImportLayer.Profiles);
            Check(preview.CanApply && preview.Prices.Count == 0 && revision == store.LibraryRevision());
            workflow.Apply(preview);
            var cards = ArmyReferences.ForArmy(DetachmentRules.WithSelection(ArmyList.New("Adeptus Custodes"), ["Lions of the Emperor"]),
                store.LoadDataset()).Where(card => card.Section == "Stratagems").ToList();
            Check(cards.Count == 13 && cards.All(card => card.Source?.ContentHash == pack.Source.ContentHash)
                && cards.Single(card => card.Name == "UNLEASH THE LIONS").DisplayText.Contains("persisting effects"));
        });
    }

    private static void Check(bool success)
    {
        if (!success) throw new Exception("URL import regression assertion failed.");
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new Exception("An invalid source link was accepted.");
    }

    private sealed class Handler(Func<Uri, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = respond(request.RequestUri!);
            response.RequestMessage = request;
            return Task.FromResult(response);
        }
    }
}
