using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Infrastructure;

namespace NovinAccounting.Application;

public sealed record PosProviderDescriptor(
    PosPspType PspType,
    string DisplayName,
    string ShortName,
    int? DefaultPort,
    string OfficialSdkHint,
    string ProtocolNote,
    bool HasDirectProtocol,
    bool SupportsLocalBridge,
    bool SupportsInquiry,
    bool SupportsVoid,
    bool SupportsRefund,
    PosConnectionType[] SupportedConnections,
    string RequiresSdkMessage);

public sealed record PosPaymentRequest(
    string IdempotencyKey,
    decimal Amount,
    string Currency,
    string? InvoiceHint = null,
    string? Description = null);

public sealed record PosRefundRequest(
    string IdempotencyKey,
    string OriginalIdempotencyKey,
    string? OriginalTraceNumber,
    string? OriginalReferenceNumber,
    decimal Amount,
    bool IsVoid);

public sealed record PosPaymentResponse(
    PosTransactionStatus Status,
    string? ResponseCode,
    string? ResponseMessage,
    string? TraceNumber,
    string? ReferenceNumber,
    string? MaskedCardNumber,
    string? RawNote = null);

public sealed record PosConnectionTestResult(
    PosConnectionStatus Status,
    string Message,
    int? LatencyMs = null);

public interface IPosProvider
{
    PosProviderDescriptor Descriptor { get; }

    Task<PosConnectionTestResult> TestConnectionAsync(
        PosTerminal terminal,
        CancellationToken ct = default);

    Task<PosPaymentResponse> SendPurchaseAsync(
        PosTerminal terminal,
        PosPaymentRequest request,
        Action<PosTransactionStatus, string>? onStatusChanged = null,
        CancellationToken ct = default);

    Task<PosPaymentResponse> InquireTransactionAsync(
        PosTerminal terminal,
        string idempotencyKey,
        string? traceNumber,
        CancellationToken ct = default);

    Task<PosPaymentResponse> VoidOrRefundAsync(
        PosTerminal terminal,
        PosRefundRequest request,
        CancellationToken ct = default);
}

public static class PosCardMasker
{
    /// <summary>
    /// Ensures a full card PAN is NEVER stored in the database.
    /// Converts 12..19 digit PANs to masked format like 603799******1234.
    /// </summary>
    public static string? Mask(string? rawPan)
    {
        if (string.IsNullOrWhiteSpace(rawPan)) return null;

        var normalized = BankHelper.NormalizeDigits(rawPan).Trim()
            .Replace(" ", "")
            .Replace("-", "")
            .Replace("x", "*")
            .Replace("X", "*");

        if (normalized.Length == 0) return null;

        // If already masked and contains no long contiguous digit run (>= 10), keep normalized mask.
        if (normalized.Contains('*') && !Regex.IsMatch(normalized, @"\d{10,}"))
            return normalized.Length > 24 ? normalized[..24] : normalized;

        var digitsOnly = Regex.Replace(normalized, @"\D", "");
        if (digitsOnly.Length == 0) return null;

        if (digitsOnly.Length >= 12)
        {
            var head = digitsOnly[..6];
            var tail = digitsOnly[^4..];
            var stars = new string('*', Math.Clamp(digitsOnly.Length - 10, 4, 9));
            return $"{head}{stars}{tail}";
        }

        if (digitsOnly.Length >= 8)
            return $"{digitsOnly[..4]}****{digitsOnly[^2..]}";

        return "****";
    }
}

/// <summary>
/// Encrypts sensitive POS merchant keys/tokens at rest using AES-256-GCM
/// with a runtime-generated key stored in the user's local app data folder (no hardcoded secrets).
/// </summary>
public static class PosCredentialProtector
{
    private const string Prefix = "enc:v1:";

    private static string DefaultKeyFilePath()
    {
        var dbDir = Path.GetDirectoryName(NovinDbContext.GetDefaultDbPath()) ?? AppContext.BaseDirectory;
        Directory.CreateDirectory(dbDir);
        return Path.Combine(dbDir, ".poskey");
    }

    private static byte[] LoadOrCreateKey(string? keyFilePath)
    {
        var path = string.IsNullOrWhiteSpace(keyFilePath) ? DefaultKeyFilePath() : keyFilePath;
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        if (File.Exists(path))
        {
            var existing = File.ReadAllBytes(path);
            if (existing.Length == 32) return existing;
        }

        var key = RandomNumberGenerator.GetBytes(32);
        File.WriteAllBytes(path, key);
        try
        {
            File.SetAttributes(path, FileAttributes.Hidden);
        }
        catch
        {
            // Non-fatal on filesystems that don't support Hidden attribute.
        }
        return key;
    }

    public static string? Protect(string? plaintext, string? keyFilePath = null)
    {
        if (string.IsNullOrWhiteSpace(plaintext)) return null;
        if (plaintext.StartsWith(Prefix, StringComparison.Ordinal)) return plaintext;

        var key = LoadOrCreateKey(keyFilePath);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var plainBytes = Encoding.UTF8.GetBytes(plaintext.Trim());
        var cipher = new byte[plainBytes.Length];
        var tag = new byte[16];

        using var aes = new AesGcm(key, 16);
        aes.Encrypt(nonce, plainBytes, cipher, tag);

        var combined = new byte[nonce.Length + tag.Length + cipher.Length];
        Buffer.BlockCopy(nonce, 0, combined, 0, nonce.Length);
        Buffer.BlockCopy(tag, 0, combined, nonce.Length, tag.Length);
        Buffer.BlockCopy(cipher, 0, combined, nonce.Length + tag.Length, cipher.Length);
        return Prefix + Convert.ToBase64String(combined);
    }

    public static string? Unprotect(string? protectedValue, string? keyFilePath = null)
    {
        if (string.IsNullOrWhiteSpace(protectedValue)) return null;
        if (!protectedValue.StartsWith(Prefix, StringComparison.Ordinal)) return null;

        try
        {
            var key = LoadOrCreateKey(keyFilePath);
            var combined = Convert.FromBase64String(protectedValue[Prefix.Length..]);
            if (combined.Length < 28) return null;

            var nonce = combined[..12];
            var tag = combined[12..28];
            var cipher = combined[28..];
            var plain = new byte[cipher.Length];

            using var aes = new AesGcm(key, 16);
            aes.Decrypt(nonce, cipher, tag, plain);
            return Encoding.UTF8.GetString(plain);
        }
        catch
        {
            return null;
        }
    }

    public static string MaskForDisplay(string? protectedValue) =>
        string.IsNullOrWhiteSpace(protectedValue) ? "" : "••••••••";
}

public static class PosHelper
{
    public static string PspLabel(PosPspType psp) => PosProviderRegistry.GetDescriptor(psp).DisplayName;

    public static string ConnectionTypeLabel(PosConnectionType type) => type switch
    {
        PosConnectionType.Lan => "شبکه (TCP/IP LAN)",
        PosConnectionType.LocalService => "سرویس واسط محلی (HTTP/JSON)",
        PosConnectionType.Usb => "کابل USB",
        PosConnectionType.Serial => "پورت سریال (COM)",
        PosConnectionType.SdkDll => "کتابخانه رسمی (SDK/DLL)",
        _ => "نامشخص",
    };

    public static string ConnectionStatusLabel(PosConnectionStatus status) => status switch
    {
        PosConnectionStatus.Connected => "متصل / آماده",
        PosConnectionStatus.Disconnected => "عدم پاسخ / قطع",
        PosConnectionStatus.SdkRequired => "نیازمند SDK یا مستندات PSP",
        PosConnectionStatus.Error => "خطای پیکربندی",
        _ => "بررسی‌نشده",
    };

    public static string TransactionStatusLabel(PosTransactionStatus status) => status switch
    {
        PosTransactionStatus.Pending => "در انتظار پرداخت",
        PosTransactionStatus.SendingAmount => "در حال ارسال مبلغ",
        PosTransactionStatus.WaitingForCard => "در انتظار کارت کشیدن",
        PosTransactionStatus.Succeeded => "موفق",
        PosTransactionStatus.Failed => "ناموفق",
        PosTransactionStatus.Cancelled => "لغوشده",
        PosTransactionStatus.Unknown => "نامشخص (نیازمند استعلام)",
        _ => "نامشخص",
    };

    public static string TransactionTypeLabel(PosTransactionType type) => type switch
    {
        PosTransactionType.Purchase => "خرید",
        PosTransactionType.Void => "ابطال تراکنش",
        PosTransactionType.Refund => "بازگشت وجه",
        _ => "نامشخص",
    };

    public static bool IsFinalFailure(PosTransactionStatus status) =>
        status is PosTransactionStatus.Failed or PosTransactionStatus.Cancelled;

    public static async Task<PosConnectionTestResult> TestTcpReachabilityAsync(
        string? ip,
        int? port,
        int timeoutMs = 4000,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(ip))
            return new PosConnectionTestResult(PosConnectionStatus.Error, "آدرس IP دستگاه کارتخوان وارد نشده است.");
        if (!port.HasValue || port.Value is < 1 or > 65535)
            return new PosConnectionTestResult(PosConnectionStatus.Error, "شماره Port معتبر (۱ تا ۶۵۵۳۵) وارد نشده است.");

        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            using var client = new TcpClient();
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(timeoutMs);
            await client.ConnectAsync(ip.Trim(), port.Value, timeoutCts.Token);
            sw.Stop();
            return new PosConnectionTestResult(
                PosConnectionStatus.Connected,
                $"ارتباط TCP با {ip.Trim()}:{port.Value} برقرار شد.",
                (int)sw.ElapsedMilliseconds);
        }
        catch (OperationCanceledException)
        {
            return new PosConnectionTestResult(
                PosConnectionStatus.Disconnected,
                $"مهلت اتصال TCP به {ip.Trim()}:{port.Value} به پایان رسید (Timeout).");
        }
        catch (Exception ex)
        {
            return new PosConnectionTestResult(
                PosConnectionStatus.Disconnected,
                $"عدم امکان اتصال به {ip.Trim()}:{port.Value}: {ex.Message}");
        }
    }
}

/// <summary>
/// Real HTTP/JSON local bridge provider for PC-POS middleware services
/// listening on localhost (e.g. http://127.0.0.1:8090). Never fakes success.
/// Contract:
///   GET  /ping (fallback /health)
///   POST /purchase { idempotencyKey, terminalId, merchantId, amount, currency, invoiceHint, description }
///   POST /inquiry  { idempotencyKey, terminalId, traceNumber }
///   POST /void     { idempotencyKey, originalIdempotencyKey, originalTraceNumber, originalReferenceNumber, terminalId, amount }
///   POST /refund   { idempotencyKey, originalIdempotencyKey, originalTraceNumber, originalReferenceNumber, terminalId, amount }
/// </summary>
public sealed class LocalHttpJsonBridgeProvider : IPosProvider
{
    private readonly PosProviderDescriptor _descriptor;
    private readonly HttpMessageHandler? _customHandler;

    public LocalHttpJsonBridgeProvider(PosProviderDescriptor descriptor, HttpMessageHandler? customHandler = null)
    {
        _descriptor = descriptor;
        _customHandler = customHandler;
    }

    public PosProviderDescriptor Descriptor => _descriptor;

    private HttpClient CreateClient(PosTerminal terminal, TimeSpan timeout)
    {
        var client = _customHandler is not null
            ? new HttpClient(_customHandler, disposeHandler: false)
            : new HttpClient();
        client.Timeout = timeout;

        var secret = PosCredentialProtector.Unprotect(terminal.ProtectedCredentials);
        if (!string.IsNullOrWhiteSpace(secret))
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", secret);
            client.DefaultRequestHeaders.TryAddWithoutValidation("X-POS-Key", secret);
        }
        return client;
    }

    private static (Uri? BaseUri, string? Error) ValidateBaseUrl(PosTerminal terminal)
    {
        if (string.IsNullOrWhiteSpace(terminal.LocalServiceUrl))
            return (null, "آدرس سرویس واسط محلی (مثلاً http://127.0.0.1:8090) تنظیم نشده است.");
        if (!Uri.TryCreate(terminal.LocalServiceUrl.Trim().TrimEnd('/') + "/", UriKind.Absolute, out var uri))
            return (null, "آدرس سرویس واسط محلی نامعتبر است.");
        if (uri.Scheme is not ("http" or "https"))
            return (null, "آدرس سرویس واسط باید با http:// یا https:// شروع شود.");
        return (uri, null);
    }

    public async Task<PosConnectionTestResult> TestConnectionAsync(PosTerminal terminal, CancellationToken ct = default)
    {
        var (baseUri, error) = ValidateBaseUrl(terminal);
        if (baseUri is null)
            return new PosConnectionTestResult(PosConnectionStatus.Error, error!);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            using var client = CreateClient(terminal, TimeSpan.FromSeconds(5));
            using var pingResp = await client.GetAsync(new Uri(baseUri, "ping"), ct);
            if (pingResp.IsSuccessStatusCode)
            {
                sw.Stop();
                return new PosConnectionTestResult(
                    PosConnectionStatus.Connected,
                    $"سرویس واسط محلی در {baseUri} پاسخ داد (کد {(int)pingResp.StatusCode}).",
                    (int)sw.ElapsedMilliseconds);
            }

            if (pingResp.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                using var healthResp = await client.GetAsync(new Uri(baseUri, "health"), ct);
                sw.Stop();
                if (healthResp.IsSuccessStatusCode)
                    return new PosConnectionTestResult(
                        PosConnectionStatus.Connected,
                        $"سرویس واسط محلی در {baseUri} پاسخ داد.",
                        (int)sw.ElapsedMilliseconds);
            }

            sw.Stop();
            return new PosConnectionTestResult(
                PosConnectionStatus.Error,
                $"سرویس واسط محلی پاسخ ناموفق داد (HTTP {(int)pingResp.StatusCode}).",
                (int)sw.ElapsedMilliseconds);
        }
        catch (OperationCanceledException)
        {
            return new PosConnectionTestResult(PosConnectionStatus.Disconnected, "مهلت پاسخ سرویس واسط محلی به پایان رسید.");
        }
        catch (Exception ex)
        {
            return new PosConnectionTestResult(PosConnectionStatus.Disconnected, $"عدم دسترسی به سرویس واسط محلی: {ex.Message}");
        }
    }

    public async Task<PosPaymentResponse> SendPurchaseAsync(
        PosTerminal terminal,
        PosPaymentRequest request,
        Action<PosTransactionStatus, string>? onStatusChanged = null,
        CancellationToken ct = default)
    {
        var (baseUri, error) = ValidateBaseUrl(terminal);
        if (baseUri is null)
            return new PosPaymentResponse(PosTransactionStatus.Failed, "CONFIG_ERROR", error, null, null, null);

        var timeout = TimeSpan.FromSeconds(Math.Clamp(terminal.TimeoutSeconds, 15, 300));
        onStatusChanged?.Invoke(PosTransactionStatus.SendingAmount, "در حال ارسال مبلغ به سرویس کارتخوان...");

        var payload = new
        {
            idempotencyKey = request.IdempotencyKey,
            terminalId = terminal.TerminalId,
            merchantId = terminal.MerchantId,
            pspType = terminal.PspType.ToString(),
            amount = request.Amount,
            currency = request.Currency,
            invoiceHint = request.InvoiceHint,
            description = request.Description,
        };

        try
        {
            using var client = CreateClient(terminal, timeout);
            using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            onStatusChanged?.Invoke(PosTransactionStatus.WaitingForCard, "لطفاً کارت بکشید یا روی دستگاه رمز را وارد کنید...");

            using var resp = await client.PostAsync(new Uri(baseUri, "purchase"), content, ct);
            var body = await resp.Content.ReadAsStringAsync(ct);
            return ParseBridgeResponse(body, resp.IsSuccessStatusCode, (int)resp.StatusCode, treatParseErrorAsUnknown: true);
        }
        catch (OperationCanceledException)
        {
            return new PosPaymentResponse(
                PosTransactionStatus.Unknown,
                "TIMEOUT",
                "مهلت دریافت پاسخ از کارتخوان به پایان رسید. وضعیت تراکنش نامشخص است؛ پیش از تلاش مجدد استعلام بگیرید.",
                null, null, null, "Timeout / Cancelled waiting for response");
        }
        catch (HttpRequestException ex)
        {
            return new PosPaymentResponse(
                PosTransactionStatus.Unknown,
                "NETWORK_ERROR",
                $"ارتباط با سرویس کارتخوان قطع شد. وضعیت تراکنش نامشخص است؛ پیش از تلاش مجدد استعلام بگیرید. ({ex.Message})",
                null, null, null, ex.Message);
        }
        catch (Exception ex)
        {
            return new PosPaymentResponse(
                PosTransactionStatus.Unknown,
                "UNEXPECTED_ERROR",
                $"خطای غیرمنتظره پس از ارسال درخواست به کارتخوان: {ex.Message}",
                null, null, null, ex.Message);
        }
    }

    public async Task<PosPaymentResponse> InquireTransactionAsync(
        PosTerminal terminal,
        string idempotencyKey,
        string? traceNumber,
        CancellationToken ct = default)
    {
        var (baseUri, error) = ValidateBaseUrl(terminal);
        if (baseUri is null)
            return new PosPaymentResponse(PosTransactionStatus.Unknown, "CONFIG_ERROR", error, null, null, null);

        var payload = new
        {
            idempotencyKey,
            terminalId = terminal.TerminalId,
            merchantId = terminal.MerchantId,
            traceNumber,
        };

        try
        {
            using var client = CreateClient(terminal, TimeSpan.FromSeconds(25));
            using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var resp = await client.PostAsync(new Uri(baseUri, "inquiry"), content, ct);
            var body = await resp.Content.ReadAsStringAsync(ct);
            return ParseBridgeResponse(body, resp.IsSuccessStatusCode, (int)resp.StatusCode, treatParseErrorAsUnknown: true);
        }
        catch (Exception ex)
        {
            return new PosPaymentResponse(
                PosTransactionStatus.Unknown,
                "INQUIRY_ERROR",
                $"استعلام نتیجه تراکنش انجام نشد: {ex.Message}",
                null, null, null, ex.Message);
        }
    }

    public async Task<PosPaymentResponse> VoidOrRefundAsync(
        PosTerminal terminal,
        PosRefundRequest request,
        CancellationToken ct = default)
    {
        var (baseUri, error) = ValidateBaseUrl(terminal);
        if (baseUri is null)
            return new PosPaymentResponse(PosTransactionStatus.Failed, "CONFIG_ERROR", error, null, null, null);

        var endpoint = request.IsVoid ? "void" : "refund";
        var payload = new
        {
            idempotencyKey = request.IdempotencyKey,
            originalIdempotencyKey = request.OriginalIdempotencyKey,
            originalTraceNumber = request.OriginalTraceNumber,
            originalReferenceNumber = request.OriginalReferenceNumber,
            terminalId = terminal.TerminalId,
            merchantId = terminal.MerchantId,
            amount = request.Amount,
        };

        try
        {
            using var client = CreateClient(terminal, TimeSpan.FromSeconds(Math.Clamp(terminal.TimeoutSeconds, 15, 180)));
            using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var resp = await client.PostAsync(new Uri(baseUri, endpoint), content, ct);
            var body = await resp.Content.ReadAsStringAsync(ct);
            return ParseBridgeResponse(body, resp.IsSuccessStatusCode, (int)resp.StatusCode, treatParseErrorAsUnknown: true);
        }
        catch (Exception ex)
        {
            return new PosPaymentResponse(
                PosTransactionStatus.Unknown,
                "REFUND_ERROR",
                $"خطا در ارسال درخواست {(request.IsVoid ? "ابطال" : "بازگشت وجه")}: {ex.Message}",
                null, null, null, ex.Message);
        }
    }

    private static PosPaymentResponse ParseBridgeResponse(string body, bool httpOk, int statusCode, bool treatParseErrorAsUnknown)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return new PosPaymentResponse(
                PosTransactionStatus.Unknown,
                $"HTTP_{statusCode}",
                "پاسخ خالی از سرویس کارتخوان دریافت شد. لطفاً استعلام بگیرید.",
                null, null, null);
        }

        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;

            var code = TryGetString(root, "responseCode", "code", "errorCode");
            var msg = TryGetString(root, "message", "responseMessage", "error", "description");
            var trace = TryGetString(root, "traceNumber", "trace", "stan", "trackingNumber");
            var rrn = TryGetString(root, "referenceNumber", "rrn", "refNum", "retrievalRef");
            var rawPan = TryGetString(root, "maskedCardNumber", "maskedPan", "cardNumber", "pan");
            var maskedPan = PosCardMasker.Mask(rawPan);
            var statusStr = TryGetString(root, "status")?.Trim().ToLowerInvariant();
            var cancelledFlag = TryGetBool(root, "cancelled") == true || TryGetBool(root, "isCancelled") == true;
            var successFlag = TryGetBool(root, "success") ?? TryGetBool(root, "isSuccess");

            PosTransactionStatus status;
            if (cancelledFlag || statusStr is "cancelled" or "canceled" or "cancel")
            {
                status = PosTransactionStatus.Cancelled;
            }
            else if (statusStr is "unknown" or "pending" or "timeout")
            {
                status = PosTransactionStatus.Unknown;
            }
            else if (successFlag == true || statusStr is "succeeded" or "success" or "approved" || (successFlag is null && code == "00" && httpOk))
            {
                status = PosTransactionStatus.Succeeded;
            }
            else if (successFlag == false || statusStr is "failed" or "declined" or "error" || !httpOk)
            {
                status = PosTransactionStatus.Failed;
            }
            else
            {
                status = PosTransactionStatus.Unknown;
            }

            return new PosPaymentResponse(
                status,
                code ?? (httpOk ? null : $"HTTP_{statusCode}"),
                msg ?? (status == PosTransactionStatus.Succeeded ? "تراکنش با موفقیت انجام شد." : "پاسخ ناموفق یا نامشخص از سرویس کارتخوان."),
                trace,
                rrn,
                maskedPan,
                body.Length > 500 ? body[..500] : body);
        }
        catch (JsonException)
        {
            return new PosPaymentResponse(
                treatParseErrorAsUnknown ? PosTransactionStatus.Unknown : PosTransactionStatus.Failed,
                "INVALID_JSON",
                "ساختار پاسخ سرویس کارتخوان قابل خواندن نیست. وضعیت تراکنش نامشخص است؛ استعلام بگیرید.",
                null, null, null,
                body.Length > 300 ? body[..300] : body);
        }
    }

    private static string? TryGetString(JsonElement root, params string[] names)
    {
        foreach (var name in names)
        {
            foreach (var prop in root.EnumerateObject())
            {
                if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return prop.Value.ValueKind switch
                    {
                        JsonValueKind.String => prop.Value.GetString(),
                        JsonValueKind.Number => prop.Value.GetRawText(),
                        _ => null,
                    };
                }
            }
        }
        return null;
    }

    private static bool? TryGetBool(JsonElement root, string name)
    {
        foreach (var prop in root.EnumerateObject())
        {
            if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                if (prop.Value.ValueKind == JsonValueKind.True) return true;
                if (prop.Value.ValueKind == JsonValueKind.False) return false;
            }
        }
        return null;
    }
}

/// <summary>
/// Honest PSP adapter for Iranian payment companies whose official SDK/DLL or merchant keys
/// are not bundled with NovinBin. Performs real TCP/DLL diagnostics when applicable,
/// delegates to LocalHttpJsonBridgeProvider if the operator configures a local HTTP bridge,
/// and explicitly returns "نیازمند SDK یا مستندات PSP" for direct calls — NEVER simulates success.
/// </summary>
public sealed class IranianPspAdapter : IPosProvider
{
    private readonly PosProviderDescriptor _descriptor;
    private readonly LocalHttpJsonBridgeProvider _bridgeFallback;

    public IranianPspAdapter(PosProviderDescriptor descriptor, HttpMessageHandler? bridgeHandler = null)
    {
        _descriptor = descriptor;
        _bridgeFallback = new LocalHttpJsonBridgeProvider(descriptor, bridgeHandler);
    }

    public PosProviderDescriptor Descriptor => _descriptor;

    public async Task<PosConnectionTestResult> TestConnectionAsync(PosTerminal terminal, CancellationToken ct = default)
    {
        if (terminal.ConnectionType == PosConnectionType.LocalService && !string.IsNullOrWhiteSpace(terminal.LocalServiceUrl))
            return await _bridgeFallback.TestConnectionAsync(terminal, ct);

        if (terminal.ConnectionType == PosConnectionType.Lan)
        {
            var port = terminal.Port ?? _descriptor.DefaultPort;
            var tcp = await PosHelper.TestTcpReachabilityAsync(terminal.IpAddress, port, 4000, ct);
            if (tcp.Status == PosConnectionStatus.Connected)
            {
                return new PosConnectionTestResult(
                    PosConnectionStatus.SdkRequired,
                    $"{tcp.Message} — {_descriptor.RequiresSdkMessage}",
                    tcp.LatencyMs);
            }
            return tcp;
        }

        if (terminal.ConnectionType == PosConnectionType.SdkDll)
        {
            if (string.IsNullOrWhiteSpace(terminal.SdkDllPath))
                return new PosConnectionTestResult(PosConnectionStatus.SdkRequired, $"مسیر فایل DLL رسمی وارد نشده است. {_descriptor.RequiresSdkMessage}");
            if (!File.Exists(terminal.SdkDllPath))
                return new PosConnectionTestResult(PosConnectionStatus.Error, $"فایل DLL در مسیر «{terminal.SdkDllPath}» یافت نشد.");
            return new PosConnectionTestResult(PosConnectionStatus.SdkRequired, $"فایل DLL یافت شد، اما بارگذاری پروتکل اختصاصی نیازمند پیکربندی رسمی است. {_descriptor.RequiresSdkMessage}");
        }

        if (terminal.ConnectionType is PosConnectionType.Usb or PosConnectionType.Serial)
        {
            var portInfo = string.IsNullOrWhiteSpace(terminal.ComPort) ? "پورت COM تعیین نشده" : $"پورت {terminal.ComPort}";
            return new PosConnectionTestResult(
                PosConnectionStatus.SdkRequired,
                $"{portInfo} — {_descriptor.RequiresSdkMessage}");
        }

        return new PosConnectionTestResult(PosConnectionStatus.SdkRequired, _descriptor.RequiresSdkMessage);
    }

    public Task<PosPaymentResponse> SendPurchaseAsync(
        PosTerminal terminal,
        PosPaymentRequest request,
        Action<PosTransactionStatus, string>? onStatusChanged = null,
        CancellationToken ct = default)
    {
        if (terminal.ConnectionType == PosConnectionType.LocalService && !string.IsNullOrWhiteSpace(terminal.LocalServiceUrl))
            return _bridgeFallback.SendPurchaseAsync(terminal, request, onStatusChanged, ct);

        return Task.FromResult(new PosPaymentResponse(
            PosTransactionStatus.Failed,
            "SDK_REQUIRED",
            _descriptor.RequiresSdkMessage,
            null,
            null,
            null,
            $"No bundled SDK for {_descriptor.PspType}; direct payment blocked safely."));
    }

    public Task<PosPaymentResponse> InquireTransactionAsync(
        PosTerminal terminal,
        string idempotencyKey,
        string? traceNumber,
        CancellationToken ct = default)
    {
        if (terminal.ConnectionType == PosConnectionType.LocalService && !string.IsNullOrWhiteSpace(terminal.LocalServiceUrl))
            return _bridgeFallback.InquireTransactionAsync(terminal, idempotencyKey, traceNumber, ct);

        return Task.FromResult(new PosPaymentResponse(
            PosTransactionStatus.Unknown,
            "SDK_REQUIRED",
            $"امکان استعلام مستقیم وجود ندارد. {_descriptor.RequiresSdkMessage}",
            null, null, null));
    }

    public Task<PosPaymentResponse> VoidOrRefundAsync(
        PosTerminal terminal,
        PosRefundRequest request,
        CancellationToken ct = default)
    {
        if (terminal.ConnectionType == PosConnectionType.LocalService && !string.IsNullOrWhiteSpace(terminal.LocalServiceUrl))
            return _bridgeFallback.VoidOrRefundAsync(terminal, request, ct);

        return Task.FromResult(new PosPaymentResponse(
            PosTransactionStatus.Failed,
            "UNSUPPORTED",
            $"ابطال / بازگشت وجه مستقیم برای «{_descriptor.DisplayName}» بدون سرویس واسط یا SDK رسمی پشتیبانی نمی‌شود.",
            null, null, null));
    }
}

public static class PosProviderRegistry
{
    private static readonly PosProviderDescriptor[] Descriptors =
    {
        new(
            PosPspType.GenericLocalHttpBridge,
            "سرویس واسط محلی (HTTP/JSON Bridge)",
            "واسط محلی",
            8090,
            "قرارداد استاندارد HTTP/JSON روی 127.0.0.1",
            "پشتیبانی واقعی از /ping ، /purchase ، /inquiry ، /void و /refund با کلید یکتا (Idempotency Key).",
            HasDirectProtocol: true,
            SupportsLocalBridge: true,
            SupportsInquiry: true,
            SupportsVoid: true,
            SupportsRefund: true,
            new[] { PosConnectionType.LocalService },
            "آدرس سرویس واسط محلی (مثلاً http://127.0.0.1:8090) باید تنظیم و سرویس در حال اجرا باشد."),
        new(
            PosPspType.SamanSep,
            "پرداخت الکترونیک سامان (SEP / SSP1126)",
            "سامان (SEP)",
            1197,
            "SSP1126.PcPos.dll / کلید MAC ترمینال",
            "پروتکل TCP دودویی ISO-8583 روی پورت پیش‌فرض 1197 با امضای DES-MAC؛ یا اتصال از طریق سرویس واسط محلی HTTP/JSON.",
            HasDirectProtocol: false,
            SupportsLocalBridge: true,
            SupportsInquiry: false,
            SupportsVoid: false,
            SupportsRefund: false,
            new[] { PosConnectionType.Lan, PosConnectionType.LocalService, PosConnectionType.SdkDll, PosConnectionType.Usb, PosConnectionType.Serial },
            "نیازمند SDK یا مستندات PSP: ارسال مستقیم به سامان نیازمند SSP1126.PcPos.dll و پیکربندی کلید MAC ترمینال یا سرویس واسط محلی HTTP/JSON است."),
        new(
            PosPspType.BehPardakhtMellat,
            "به‌پرداخت ملت (BPM)",
            "به‌پرداخت ملت",
            1024,
            "سرویس pospc_bpm / DLL رسمی به‌پرداخت",
            "ارتباط معمول از طریق سرویس ویندوز pospc_bpm و پورت TCP 1024؛ یا سرویس واسط محلی HTTP/JSON.",
            HasDirectProtocol: false,
            SupportsLocalBridge: true,
            SupportsInquiry: false,
            SupportsVoid: false,
            SupportsRefund: false,
            new[] { PosConnectionType.Lan, PosConnectionType.LocalService, PosConnectionType.SdkDll, PosConnectionType.Usb, PosConnectionType.Serial },
            "نیازمند SDK یا مستندات PSP: اتصال مستقیم به به‌پرداخت ملت نیازمند سرویس رسمی pospc_bpm و فایل‌های SDK شرکت یا سرویس واسط محلی است."),
        new(
            PosPspType.ParsianTop,
            "تجارت الکترونیک پارسیان (PEC / TOP)",
            "پارسیان (PEC)",
            null,
            "POS_PC_API.dll / SDK رسمی پارسیان",
            "نیازمند SDK و سرویس PC-POS رسمی شرکت تجارت الکترونیک پارسیان یا سرویس واسط محلی HTTP/JSON.",
            HasDirectProtocol: false,
            SupportsLocalBridge: true,
            SupportsInquiry: false,
            SupportsVoid: false,
            SupportsRefund: false,
            new[] { PosConnectionType.Lan, PosConnectionType.LocalService, PosConnectionType.SdkDll, PosConnectionType.Usb, PosConnectionType.Serial },
            "نیازمند SDK یا مستندات PSP: برای اتصال مستقیم به کارتخوان پارسیان باید SDK رسمی PEC یا سرویس واسط محلی نصب شود."),
        new(
            PosPspType.IranKish,
            "ایران‌کیش (IKCC)",
            "ایران‌کیش",
            null,
            "SDK / Windows Service رسمی ایران‌کیش",
            "پروتکل اختصاصی ایران‌کیش نیازمند پکیج رسمی پذیرنده یا سرویس واسط محلی HTTP/JSON است.",
            HasDirectProtocol: false,
            SupportsLocalBridge: true,
            SupportsInquiry: false,
            SupportsVoid: false,
            SupportsRefund: false,
            new[] { PosConnectionType.Lan, PosConnectionType.LocalService, PosConnectionType.SdkDll, PosConnectionType.Usb, PosConnectionType.Serial },
            "نیازمند SDK یا مستندات PSP: برای تراکنش مستقیم روی کارتخوان ایران‌کیش، SDK رسمی IKCC یا سرویس واسط محلی الزامی است."),
        new(
            PosPspType.SadadMelli,
            "پرداخت الکترونیک سداد (بانک ملی)",
            "سداد (ملی)",
            null,
            "Sadad.PcPos SDK رسمی",
            "نیازمند نصب کتابخانه/سرویس رسمی Sadad PC-POS و فعال‌سازی روی ترمینال بانکی.",
            HasDirectProtocol: false,
            SupportsLocalBridge: true,
            SupportsInquiry: false,
            SupportsVoid: false,
            SupportsRefund: false,
            new[] { PosConnectionType.Lan, PosConnectionType.LocalService, PosConnectionType.SdkDll, PosConnectionType.Usb, PosConnectionType.Serial },
            "نیازمند SDK یا مستندات PSP: برای کارتخوان سداد، کتابخانه رسمی Sadad.PcPos یا سرویس واسط محلی الزامی است."),
        new(
            PosPspType.AsanPardakht,
            "آسان‌پرداخت پرشین (AP)",
            "آسان‌پرداخت",
            null,
            "SDK / سرویس ویندوز رسمی آسان‌پرداخت",
            "نیازمند مستندات پذیرنده و فایل‌های رسمی PC-POS آسان‌پرداخت یا سرویس واسط محلی HTTP/JSON.",
            HasDirectProtocol: false,
            SupportsLocalBridge: true,
            SupportsInquiry: false,
            SupportsVoid: false,
            SupportsRefund: false,
            new[] { PosConnectionType.Lan, PosConnectionType.LocalService, PosConnectionType.SdkDll, PosConnectionType.Usb, PosConnectionType.Serial },
            "نیازمند SDK یا مستندات PSP: اتصال مستقیم به آسان‌پرداخت نیازمند SDK رسمی شرکت یا سرویس واسط محلی است."),
        new(
            PosPspType.PasargadPep,
            "پرداخت الکترونیک پاسارگاد (PEP)",
            "پاسارگاد (PEP)",
            null,
            "SDK رسمی PEP / درایور اختصاصی",
            "پروتکل PC-POS اختصاصی نیازمند SDK رسمی پاسارگاد یا سرویس واسط محلی.",
            HasDirectProtocol: false,
            SupportsLocalBridge: true,
            SupportsInquiry: false,
            SupportsVoid: false,
            SupportsRefund: false,
            new[] { PosConnectionType.Lan, PosConnectionType.LocalService, PosConnectionType.SdkDll, PosConnectionType.Usb, PosConnectionType.Serial },
            "نیازمند SDK یا مستندات PSP: اتصال مستقیم به پاسارگاد نیازمند SDK رسمی PEP یا سرویس واسط محلی است."),
        new(
            PosPspType.SepehrSaderat,
            "پرداخت الکترونیک سپهر (صادرات)",
            "سپهر (صادرات)",
            null,
            "SDK رسمی سپهر صادرات",
            "پروتکل اختصاصی پذیرندگان سپهر؛ پشتیبانی از طریق SDK رسمی یا سرویس واسط محلی.",
            HasDirectProtocol: false,
            SupportsLocalBridge: true,
            SupportsInquiry: false,
            SupportsVoid: false,
            SupportsRefund: false,
            new[] { PosConnectionType.Lan, PosConnectionType.LocalService, PosConnectionType.SdkDll, PosConnectionType.Usb, PosConnectionType.Serial },
            "نیازمند SDK یا مستندات PSP: اتصال مستقیم به سپهر نیازمند SDK رسمی یا سرویس واسط محلی است."),
        new(
            PosPspType.Fanava,
            "فن‌آوا کارت",
            "فن‌آوا",
            null,
            "SDK رسمی فن‌آوا کارت",
            "پروتکل اختصاصی فن‌آوا کارت؛ پشتیبانی از طریق SDK رسمی یا سرویس واسط محلی.",
            HasDirectProtocol: false,
            SupportsLocalBridge: true,
            SupportsInquiry: false,
            SupportsVoid: false,
            SupportsRefund: false,
            new[] { PosConnectionType.Lan, PosConnectionType.LocalService, PosConnectionType.SdkDll, PosConnectionType.Usb, PosConnectionType.Serial },
            "نیازمند SDK یا مستندات PSP: اتصال مستقیم به فن‌آوا نیازمند SDK رسمی یا سرویس واسط محلی است."),
        new(
            PosPspType.Mabna,
            "مبناکارت آریا",
            "مبنا",
            null,
            "SDK رسمی مبناکارت آریا",
            "پروتکل اختصاصی مبناکارت؛ پشتیبانی از طریق SDK رسمی یا سرویس واسط محلی.",
            HasDirectProtocol: false,
            SupportsLocalBridge: true,
            SupportsInquiry: false,
            SupportsVoid: false,
            SupportsRefund: false,
            new[] { PosConnectionType.Lan, PosConnectionType.LocalService, PosConnectionType.SdkDll, PosConnectionType.Usb, PosConnectionType.Serial },
            "نیازمند SDK یا مستندات PSP: اتصال مستقیم به مبنا نیازمند SDK رسمی یا سرویس واسط محلی است."),
        new(
            PosPspType.CustomSdk,
            "سایر PSP / درایور سفارشی",
            "سفارشی",
            null,
            "DLL یا سرویس واسط محلی اختصاصی",
            "برای کارتخوان‌های سایر PSPها از آداپتور Local HTTP/JSON Bridge یا پلاگین SDK استفاده کنید.",
            HasDirectProtocol: false,
            SupportsLocalBridge: true,
            SupportsInquiry: false,
            SupportsVoid: false,
            SupportsRefund: false,
            new[] { PosConnectionType.LocalService, PosConnectionType.Lan, PosConnectionType.SdkDll, PosConnectionType.Usb, PosConnectionType.Serial },
            "نیازمند SDK یا مستندات PSP: برای این دستگاه باید سرویس واسط محلی HTTP/JSON یا SDK رسمی پیکربندی شود."),
    };

    public static IReadOnlyList<PosProviderDescriptor> GetAllDescriptors() => Descriptors;

    public static PosProviderDescriptor GetDescriptor(PosPspType pspType) =>
        Descriptors.FirstOrDefault(d => d.PspType == pspType) ?? Descriptors[0];

    public static IPosProvider Resolve(PosPspType pspType, HttpMessageHandler? bridgeHandler = null)
    {
        var desc = GetDescriptor(pspType);
        return pspType == PosPspType.GenericLocalHttpBridge
            ? new LocalHttpJsonBridgeProvider(desc, bridgeHandler)
            : new IranianPspAdapter(desc, bridgeHandler);
    }

    public static bool SupportsRefundForTerminal(PosTerminal terminal)
    {
        if (terminal.ConnectionType == PosConnectionType.LocalService && !string.IsNullOrWhiteSpace(terminal.LocalServiceUrl))
            return true;
        var desc = GetDescriptor(terminal.PspType);
        return desc.SupportsRefund || desc.SupportsVoid;
    }
}
