using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DailyWorkEditor
{
    internal enum LinkStatus { Ok, Missing, Uncertain, Skipped }

    internal sealed class LinkResult
    {
        internal readonly LinkStatus Status;
        internal readonly string Detail;

        internal LinkResult(LinkStatus status, string detail)
        {
            Status = status;
            Detail = detail;
        }
    }

    internal static class LinkChecker
    {
        internal static Task<LinkResult> CheckAsync(DailyWorkEntry entry, bool online, CancellationToken cancellationToken)
        {
            return CheckCoreAsync(entry, online, cancellationToken, Dns.GetHostAddressesAsync, SendAsync, 8000);
        }

        internal static async Task<LinkResult> CheckCoreAsync(DailyWorkEntry entry, bool online,
            CancellationToken cancellationToken, Func<string, Task<IPAddress[]>> resolve,
            Func<HttpWebRequest, Task<HttpStatusCode>> send, int timeoutMilliseconds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string target = entry.Target;
            if (entry.Kind != EntryKind.Website)
                return await Task.Run(() => CheckFile(target, File.GetAttributes), cancellationToken).ConfigureAwait(false);
            if (!online)
                return new LinkResult(LinkStatus.Skipped, Ui.T("未启用联网检查", "Online check disabled"));

            Uri uri;
            if (!PublicBookmark(target, out uri)) return SkippedWebsite();

            // DNS lookup itself cannot be cancelled on .NET Framework. A late
            // resolver must never start a request after the user has cancelled.
            using (var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                budget.CancelAfter(timeoutMilliseconds);
                var timeout = Task.Delay(Timeout.Infinite, budget.Token);
                var pending = CheckWebsite(uri, resolve, send, budget.Token);
                await Task.WhenAny(pending, timeout).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                if (budget.IsCancellationRequested)
                    return new LinkResult(LinkStatus.Uncertain, Ui.T("检查超时", "Check timed out"));
                return await pending.ConfigureAwait(false);
            }
        }

        private static async Task<LinkResult> CheckWebsite(Uri uri, Func<string, Task<IPAddress[]>> resolve,
            Func<HttpWebRequest, Task<HttpStatusCode>> send, CancellationToken token)
        {
            try
            {
                token.ThrowIfCancellationRequested();
                IPAddress[] addresses = await resolve(uri.Host).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                if (addresses.Length == 0 || !Array.TrueForAll(addresses, PublicAddress))
                    return SkippedWebsite();

                var request = WebRequest.CreateHttp(uri);
                request.Method = WebRequestMethods.Http.Head;
                request.AllowAutoRedirect = false;
                request.Proxy = null;
                request.UseDefaultCredentials = false;
                request.CookieContainer = null;
                request.KeepAlive = false;
                using (token.Register(request.Abort))
                {
                    token.ThrowIfCancellationRequested();
                    HttpStatusCode status = await send(request).ConfigureAwait(false);
                    int code = (int)status;
                    if (code >= 200 && code < 300)
                        return new LinkResult(LinkStatus.Ok, Ui.T("网站可访问", "Website reachable") + " (HTTP " + code + ")");
                    if (status == HttpStatusCode.NotFound || status == HttpStatusCode.Gone)
                        return new LinkResult(LinkStatus.Missing, Ui.T("找不到网页", "Page not found") + " (HTTP " + code + ")");
                    return new LinkResult(LinkStatus.Uncertain, Ui.T("需手动确认", "Check manually") + " (HTTP " + code + ")");
                }
            }
            catch (SocketException) { }
            catch (WebException) { }
            catch (IOException) { }
            catch (System.Security.SecurityException) { }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
            return new LinkResult(LinkStatus.Uncertain, Ui.T("无法确认网站状态", "Cannot verify website"));
        }

        private static async Task<HttpStatusCode> SendAsync(HttpWebRequest request)
        {
            try
            {
                using (var response = (HttpWebResponse)await request.GetResponseAsync().ConfigureAwait(false))
                    return response.StatusCode;
            }
            catch (WebException error)
            {
                using (var response = error.Response as HttpWebResponse)
                {
                    if (response == null) throw;
                    return response.StatusCode;
                }
            }
        }

        private static LinkResult SkippedWebsite()
        {
            return new LinkResult(LinkStatus.Skipped,
                Ui.T("仅检查不含敏感参数的公开网址", "Only simple public URLs are checked"));
        }

        private static bool PublicBookmark(string target, out Uri uri)
        {
            uri = null;
            const RegexOptions options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
            // Reject sensitive URL components before even consulting DNS.
            return target != null && target.Length <= 2048 &&
                Regex.IsMatch(target, @"\Ahttps?://(?:[a-z0-9-]{1,63}\.)+[a-z]{2,63}(?::[0-9]{1,5})?(?:/[a-z0-9._~-]{0,64})*\z", options) &&
                Uri.TryCreate(target, UriKind.Absolute, out uri) && uri.IsDefaultPort && uri.Host.Length <= 253 &&
                uri.HostNameType == UriHostNameType.Dns && !uri.IsLoopback &&
                !Regex.IsMatch(uri.Host, @"\.(?:local|localhost|localdomain|internal|home|lan|corp|arpa|test|invalid|example|onion)\z", options) &&
                !Regex.IsMatch(target, @"[a-z0-9]{20,}|[0-9]{8,}|[a-f0-9]{8}-(?:[a-f0-9]{4}-){3}[a-f0-9]{12}", options) &&
                !Regex.IsMatch(target, @"[./_-](?:auth|token|secret|private|invite|session|reset|password|share|login|signin|logout|oauth|callback|webhook|s)(?:[./_-]|\z)", options);
        }

        private static bool PublicAddress(IPAddress address)
        {
            byte[] b = address.GetAddressBytes();
            if (address.AddressFamily == AddressFamily.InterNetworkV6)
            {
                // Only ordinary global unicast. Exclude transition and documentation ranges.
                return (b[0] & 0xe0) == 0x20 &&
                    !(b[0] == 0x20 && b[1] == 1 && (b[2] <= 1 || (b[2] == 0x0d && b[3] == 0xb8))) &&
                    !(b[0] == 0x20 && b[1] == 2) && !(b[0] == 0x3f && b[1] == 0xff);
            }
            return b[0] != 0 && b[0] != 10 && b[0] != 127 && b[0] < 224 &&
                !(b[0] == 100 && b[1] >= 64 && b[1] <= 127) &&
                !(b[0] == 169 && b[1] == 254) && !(b[0] == 172 && b[1] >= 16 && b[1] <= 31) &&
                !(b[0] == 192 && (b[1] == 168 || (b[1] == 0 && (b[2] == 0 || b[2] == 2)) ||
                    (b[1] == 88 && b[2] == 99))) &&
                !(b[0] == 198 && (b[1] == 18 || b[1] == 19 || (b[1] == 51 && b[2] == 100))) &&
                !(b[0] == 203 && b[1] == 0 && b[2] == 113);
        }

        internal static LinkResult CheckFile(string target, Func<string, FileAttributes> readAttributes)
        {
            try
            {
                string path = DailyWorkStore.TrimPath(target);
                DailyWorkStore.EnsureLocal(path);
                if (!new DriveInfo(Path.GetPathRoot(path)).IsReady) return UncertainFile();
                var attributes = readAttributes(Path.GetFullPath(path));
                if ((attributes & FileAttributes.Directory) == 0)
                    return new LinkResult(LinkStatus.Ok, Ui.T("文件存在", "File exists"));
                return new LinkResult(LinkStatus.Uncertain, Ui.T("目标是文件夹", "Target is a folder"));
            }
            catch (FileNotFoundException) { return MissingFile(); }
            catch (DirectoryNotFoundException) { return MissingFile(); }
            catch (InvalidDataException) { return SkippedPath(); }
            catch (ArgumentException) { return SkippedPath(); }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            catch (IOException) { }
            catch (NotSupportedException) { }
            return UncertainFile();
        }

        private static LinkResult UncertainFile()
        {
            return new LinkResult(LinkStatus.Uncertain, Ui.T("无法确认文件是否存在", "Cannot verify file"));
        }

        private static LinkResult MissingFile()
        {
            return new LinkResult(LinkStatus.Missing, Ui.T("找不到文件", "File not found"));
        }

        private static LinkResult SkippedPath()
        {
            return new LinkResult(LinkStatus.Skipped, Ui.T("仅检查本机普通文件路径", "Only local file paths are checked"));
        }
    }
}
