using System;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace DailyWorkEditor
{
    internal static class LinkChecks
    {
        internal static void Run(string root, Action<bool, string> check)
        {
            string path = Path.Combine(root, "linked 文档.txt");
            File.WriteAllText(path, "unchanged");
            var file = new DailyWorkEntry { Kind = EntryKind.File, Target = path };
            var result = LinkChecker.CheckAsync(file, false, CancellationToken.None).GetAwaiter().GetResult();
            check(result.Status == LinkStatus.Ok && !String.IsNullOrWhiteSpace(result.Detail), "existing local file");
            check(file.Target == path && File.ReadAllText(path) == "unchanged", "check leaves entry and file alone");
            var denied = LinkChecker.CheckFile(path, p => { throw new UnauthorizedAccessException(p); });
            check(denied.Status == LinkStatus.Uncertain && !denied.Detail.Contains(path), "access denied is not missing");
            var disconnected = LinkChecker.CheckFile(path, p => { throw new DriveNotFoundException(p); });
            check(disconnected.Status == LinkStatus.Uncertain, "disconnected drive is not missing");
            file.Kind = EntryKind.Program;
            file.Target = typeof(LinkChecks).Assembly.Location;
            check(Local(file) == LinkStatus.Ok, "check a program without launching it");
            file.Target = Path.Combine(root, "gone.exe");
            check(Local(file) == LinkStatus.Missing, "missing local program");
            file.Kind = EntryKind.File;
            file.Target = Path.Combine(root, "gone", "manual.txt");
            check(Local(file) == LinkStatus.Missing, "missing parent directory");
            file.Target = root;
            check(Local(file) == LinkStatus.Uncertain, "existing directory is not a missing file");
            file.Target = @"\\example.invalid\share\file.txt";
            check(Local(file) == LinkStatus.Skipped, "reject a UNC path");
            file.Target = @"\\?\C:\file.txt";
            check(Local(file) == LinkStatus.Skipped, "reject a device path");
            file.Target = @"..\notes.txt";
            check(Local(file) == LinkStatus.Skipped, "reject a relative path");

            var web = new DailyWorkEntry { Kind = EntryKind.Website, Target = "https://example.org/guide" };
            int lookups = 0, requests = 0;
            Func<string, Task<IPAddress[]>> resolve = host =>
            {
                lookups++;
                return Task.FromResult(new[] { IPAddress.Parse("1.1.1.1") });
            };
            Func<HttpWebRequest, Task<HttpStatusCode>> send = request =>
            {
                requests++;
                check(request.Method == "HEAD" && request.RequestUri.AbsoluteUri == web.Target &&
                    !request.AllowAutoRedirect && request.Proxy == null && !request.UseDefaultCredentials &&
                    request.Credentials == null && request.CookieContainer == null && request.Referer == null,
                    "anonymous HEAD only, no redirects or proxy");
                return Task.FromResult(HttpStatusCode.OK);
            };
            var offline = LinkChecker.CheckCoreAsync(web, false, CancellationToken.None, resolve, send, 1000);
            check(offline.Result.Status == LinkStatus.Skipped && lookups == 0, "offline skips even DNS");
            var canceled = new CancellationToken(true);
            check(LinkChecker.CheckAsync(web, false, canceled).IsCanceled, "honor cancellation before work");
            check(Online(web, resolve, send).Status == LinkStatus.Ok && lookups == 1 && requests == 1,
                "one online check for one public bookmark");

            string original = web.Target;
            int sample = 0;
            foreach (string blocked in new[]
            {
                "https://user@example.org/", "https://example.org:8443/", "https://example.org/?key=private",
                "https://example.org/#secret", "https://example.org/share/code", "https://example.org/%73ecret",
                "https://example.org/a0fee5fa-df22-4ea5-ac52-93b7e293de43",
                "http://intranet/", "https://office.local/", "http://app.localhost/", "http://127.0.0.1/",
                "http://[::1]/", "http://10.1.2.3/", "ftp://example.org/", "https://example.org/\r\nX: secret"
            })
            {
                web.Target = blocked;
                check(Online(web, resolve, send).Status == LinkStatus.Skipped && lookups == 1 && requests == 1,
                    "skip sensitive or nonpublic bookmark before DNS [" + (++sample) + "]");
            }
            web.Target = original;
            foreach (string blocked in new[]
            {
                "127.0.0.1", "10.0.0.1", "172.16.0.2", "192.168.1.7", "169.254.1.2", "100.64.1.1",
                "0.0.0.0", "239.0.0.1", "::1", "::ffff:127.0.0.1", "fd00::1", "fe80::2", "2001:db8::1"
            })
            {
                var mixed = new[] { IPAddress.Parse("1.1.1.1"), IPAddress.Parse(blocked) };
                check(Online(web, host => Task.FromResult(mixed), send).Status == LinkStatus.Skipped && requests == 1,
                    "skip mixed public and nonpublic resolution " + blocked);
            }

            foreach (int code in new[] { 204, 301, 302, 401, 403, 404, 405, 410, 429, 500, 503 })
            {
                var expected = code == 204 ? LinkStatus.Ok :
                    code == 404 || code == 410 ? LinkStatus.Missing : LinkStatus.Uncertain;
                var response = Online(web, resolve, request => Task.FromResult((HttpStatusCode)code));
                check(response.Status == expected && response.Detail.Contains(code.ToString()), "HEAD response " + code);
            }
            var failure = Online(web, resolve, request => { throw new WebException("hidden"); });
            check(failure.Status == LinkStatus.Uncertain && !failure.Detail.Contains("hidden"),
                "network error has no private exception details");
            var delayedDns = new TaskCompletionSource<IPAddress[]>();
            var expired = LinkChecker.CheckCoreAsync(web, true, CancellationToken.None, host => delayedDns.Task, send, 30);
            check(expired.Wait(3000) && expired.Result.Status == LinkStatus.Uncertain, "bound a stalled DNS lookup");
            delayedDns.SetResult(new[] { IPAddress.Parse("1.1.1.1") });
            check(requests == 1, "no request after DNS timeout");
            using (var cancellation = new CancellationTokenSource())
            {
                var stalled = new TaskCompletionSource<HttpStatusCode>();
                var pending = LinkChecker.CheckCoreAsync(web, true, cancellation.Token, resolve, request => stalled.Task, 5000);
                cancellation.Cancel();
                bool stopped = false;
                try { pending.GetAwaiter().GetResult(); }
                catch (OperationCanceledException) { stopped = true; }
                stalled.SetResult(HttpStatusCode.OK);
                check(stopped && pending.IsCanceled, "cancel a pending request");
            }
        }

        private static LinkResult Online(DailyWorkEntry entry, Func<string, Task<IPAddress[]>> resolve,
            Func<HttpWebRequest, Task<HttpStatusCode>> send)
        {
            return LinkChecker.CheckCoreAsync(entry, true, CancellationToken.None, resolve, send, 1000)
                .GetAwaiter().GetResult();
        }

        private static LinkStatus Local(DailyWorkEntry entry)
        {
            return LinkChecker.CheckAsync(entry, false, CancellationToken.None).GetAwaiter().GetResult().Status;
        }
    }
}
