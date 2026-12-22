using Newtonsoft.Json;
using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace NewPrintAssistant
{
    internal sealed class LocalPrintApi : IDisposable
    {
        private readonly Dispatcher _dispatcher;
        private readonly Func<string, string> _getStyles;
        private readonly Action<ExternalPrintRequest, bool> _execute;
        private readonly object _listenerLock = new object();
        private HttpListener _listener;
        private int _operationPending;

        public LocalPrintApi(Dispatcher dispatcher, Func<string, string> getStyles, Action<ExternalPrintRequest, bool> execute)
        {
            _dispatcher = dispatcher;
            _getStyles = getStyles;
            _execute = execute;
        }

        public bool IsRunning
        {
            get
            {
                lock (_listenerLock)
                    return _listener != null && _listener.IsListening;
            }
        }

        public void Start(string address, int port)
        {
            string prefix = "http://" + address + ":" + port + "/";
            var listener = new HttpListener();
            listener.Prefixes.Add(prefix);

            lock (_listenerLock)
            {
                if (_listener != null && _listener.IsListening)
                    throw new InvalidOperationException("打印服务已经启动。");
                listener.Start();
                _listener = listener;
            }

            Task.Run(() => ListenLoopAsync(listener));
        }

        public void Stop()
        {
            HttpListener listener;
            lock (_listenerLock)
            {
                listener = _listener;
                _listener = null;
            }
            if (listener == null)
                return;

            try
            {
                if (listener.IsListening)
                    listener.Stop();
            }
            finally
            {
                listener.Close();
            }
        }

        public void Dispose()
        {
            Stop();
        }

        private async Task ListenLoopAsync(HttpListener listener)
        {
            while (listener.IsListening)
            {
                HttpListenerContext context;
                try
                {
                    context = await listener.GetContextAsync().ConfigureAwait(false);
                }
                catch (HttpListenerException)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }

                await HandleAsync(context).ConfigureAwait(false);
            }
        }

        private async Task HandleAsync(HttpListenerContext context)
        {
            try
            {
                string path = context.Request.Url.AbsolutePath.TrimEnd('/').ToLowerInvariant();
                if (context.Request.HttpMethod == "GET" && path == "/api/health")
                {
                    await WriteJsonAsync(context.Response, 200, new { ok = true, service = "NewPrintAssistant", version = "prototype" });
                    return;
                }

                if (context.Request.HttpMethod == "GET" && path == "/api/styles")
                {
                    string reportName = GetQueryValue(context.Request.Url.Query, "reportName");
                    string styles = _dispatcher.Invoke(new Func<string>(() => _getStyles(reportName)));
                    await WriteJsonAsync(context.Response, 200, new { ok = true, reportName = reportName, styleText = styles });
                    return;
                }

                bool isPreview = context.Request.HttpMethod == "POST" && path == "/api/preview";
                bool isPrint = context.Request.HttpMethod == "POST" && path == "/api/print";
                if (isPreview || isPrint)
                {
                    string body;
                    using (var reader = new StreamReader(context.Request.InputStream, context.Request.ContentEncoding ?? Encoding.UTF8))
                        body = await reader.ReadToEndAsync().ConfigureAwait(false);

                    ExternalPrintRequest request = JsonConvert.DeserializeObject<ExternalPrintRequest>(body);
                    if (request == null || string.IsNullOrWhiteSpace(request.ReportName))
                    {
                        await WriteJsonAsync(context.Response, 400, new { ok = false, error = "reportName is required" });
                        return;
                    }

                    if (Interlocked.CompareExchange(ref _operationPending, 1, 0) != 0)
                    {
                        await WriteJsonAsync(context.Response, 409, new { ok = false, error = "another print operation is pending" });
                        return;
                    }

                    _ = _dispatcher.BeginInvoke(new Action(() =>
                    {
                        try
                        {
                            _execute(request, isPrint);
                        }
                        finally
                        {
                            Interlocked.Exchange(ref _operationPending, 0);
                        }
                    }), DispatcherPriority.Normal);
                    await WriteJsonAsync(context.Response, 202, new { ok = true, accepted = true, action = isPrint ? "print" : "preview", billType = request.BillType, reportName = request.ReportName });
                    return;
                }

                await WriteJsonAsync(context.Response, 404, new { ok = false, error = "route not found" });
            }
            catch (Exception ex)
            {
                try
                {
                    await WriteJsonAsync(context.Response, 500, new { ok = false, error = ex.GetBaseException().Message });
                }
                catch
                {
                    context.Response.Abort();
                }
            }
        }

        private static async Task WriteJsonAsync(HttpListenerResponse response, int statusCode, object value)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(value));
            response.StatusCode = statusCode;
            response.ContentType = "application/json; charset=utf-8";
            response.ContentEncoding = Encoding.UTF8;
            response.ContentLength64 = bytes.Length;
            using (Stream output = response.OutputStream)
                await output.WriteAsync(bytes, 0, bytes.Length).ConfigureAwait(false);
        }

        private static string GetQueryValue(string query, string name)
        {
            if (string.IsNullOrEmpty(query))
                return string.Empty;

            foreach (string pair in query.TrimStart('?').Split('&'))
            {
                int separator = pair.IndexOf('=');
                string rawName = separator < 0 ? pair : pair.Substring(0, separator);
                string rawValue = separator < 0 ? string.Empty : pair.Substring(separator + 1);
                string decodedName = WebUtility.UrlDecode(rawName);
                if (string.Equals(decodedName, name, StringComparison.OrdinalIgnoreCase))
                    return WebUtility.UrlDecode(rawValue) ?? string.Empty;
            }
            return string.Empty;
        }
    }
}
