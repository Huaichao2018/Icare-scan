using System.Security.Cryptography;
using System.Text;
using System.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using SqlSugar;
using XfyunOcr.Api.Models;

namespace XfyunOcr.Api.Controllers;

[Route("api/SubDev/XfyunOcr")]
[Route("api/SubDev/[controller]")]
public class XfyunOcrService : ControllerBase
{
    private const string ApiUrl = "https://cbm01.cn-huabei-1.xf-yun.com/v1/private/se75ocrbm";

    private readonly IConfiguration _configuration;
    private readonly ISqlSugarClient _db;

    public XfyunOcrService(IConfiguration configuration, ISqlSugarClient db)
    {
        _configuration = configuration;
        _db = db;
    }

    [HttpGet("feedback/{question}")]
    [AllowAnonymous]
    public async Task<IActionResult> FeedBack(string question)
    {
        if (string.IsNullOrWhiteSpace(question))
        {
            return BadRequest(new { code = 10201, message = "反馈问题不能为空" });
        }

        var entity = new OcrQuestionEntity
        {
            Id = Guid.NewGuid().ToString("N"),
            Question = question,
            CreateTime = DateTime.Now
        };

        await _db.Insertable(entity).ExecuteCommandAsync();
        return Ok(new
        {
            code = 0,
            message = "反馈成功",
            data = entity
        });
    }

    [HttpPost("xfyun")]
    [AllowAnonymous]
    public async Task<IActionResult> RecognizeDocument([FromForm] IFormFile image)
    {
        if (image == null || image.Length == 0)
        {
            return HandleXfyunError(10105);
        }

        var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".bmp" };
        var fileExtension = Path.GetExtension(image.FileName).ToLowerInvariant();
        if (string.IsNullOrEmpty(fileExtension) || !allowedExtensions.Contains(fileExtension))
        {
            return HandleXfyunError(10106);
        }

        if (image.Length > 5 * 1024 * 1024)
        {
            return HandleXfyunError(10107);
        }

        try
        {
            using var memoryStream = new MemoryStream();
            await image.CopyToAsync(memoryStream);
            var base64Image = Convert.ToBase64String(memoryStream.ToArray());

            var result = await CallXfyunOcrApiAsync(base64Image);
            return Ok(new
            {
                code = 0,
                message = "识别成功",
                data = result
            });
        }
        catch (XfyunOcrException ex)
        {
            return HandleXfyunError(ex.ErrorCode);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new
            {
                code = 10999,
                message = "系统内部错误",
                detail = ex.Message
            });
        }
    }

    private async Task<string> CallXfyunOcrApiAsync(string base64Image)
    {
        var appId = _configuration["XfyunOcr:AppId"];
        var apiKey = _configuration["XfyunOcr:ApiKey"];
        var apiSecret = _configuration["XfyunOcr:ApiSecret"];

        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(apiSecret))
        {
            throw new InvalidOperationException("未配置 XfyunOcr:ApiKey 或 XfyunOcr:ApiSecret。");
        }

        var requestData = new
        {
            header = new
            {
                app_id = appId,
                status = 0
            },
            parameter = new
            {
                ocr = new
                {
                    result_option = "normal,no_line_position",
                    result_format = "json,markdown",
                    exif_option = "1",
                    result = new
                    {
                        encoding = "utf8",
                        compress = "raw",
                        format = "xml"
                    }
                }
            },
            payload = new
            {
                image = new
                {
                    encoding = "jpg",
                    image = base64Image,
                    status = 0
                }
            }
        };

        var jsonBody = JsonConvert.SerializeObject(requestData);
        var uri = new Uri(ApiUrl);
        var now = DateTime.UtcNow;
        var authorization = GenerateXfyunSignature(apiKey, apiSecret, ApiUrl, now);

        var queryParams = HttpUtility.ParseQueryString(string.Empty);
        queryParams["authorization"] = authorization;
        queryParams["host"] = uri.Host;
        queryParams["date"] = now.ToString("r");
        var requestUrl = $"{uri.Scheme}://{uri.Host}{uri.AbsolutePath}?{queryParams}";

        using var httpClient = new HttpClient();
        using var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        using var response = await httpClient.PostAsync(requestUrl, content);
        var responseContent = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            throw new XfyunOcrException(10109, $"讯飞 API 调用失败：{response.StatusCode}");
        }

        var apiResponse = JsonConvert.DeserializeObject<XfyunApiResponse>(responseContent);
        if (apiResponse == null || apiResponse.Header == null || apiResponse.Header.Code != 0)
        {
            var code = apiResponse?.Header?.Code ?? 10109;
            var message = apiResponse?.Header?.Message ?? "讯飞 OCR 返回异常";
            throw new XfyunOcrException(code, message);
        }

        var resultBase64 = apiResponse.Payload?.Result?.Text;
        if (string.IsNullOrWhiteSpace(resultBase64))
        {
            throw new XfyunOcrException(10401, "识别结果为空");
        }

        return Encoding.UTF8.GetString(Convert.FromBase64String(resultBase64));
    }

    /// <summary>
    /// 生成讯飞 API 鉴权串。
    /// </summary>
    public static string GenerateXfyunSignature(string apiKey, string apiSecret, string apiUrl, DateTime? dateTime = null)
    {
        var uri = new Uri(apiUrl);
        var date = (dateTime ?? DateTime.UtcNow).ToString("r");
        var requestLine = $"POST {uri.AbsolutePath} HTTP/1.1";
        var signatureOrigin = $"host: {uri.Host}\ndate: {date}\n{requestLine}";

        string signature;
        using (var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(apiSecret)))
        {
            signature = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(signatureOrigin)));
        }

        var authorizationOrigin = $"api_key=\"{apiKey}\", algorithm=\"hmac-sha256\", headers=\"host date request-line\", signature=\"{signature}\"";
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(authorizationOrigin));
    }

    /// <summary>
    /// 生成带鉴权参数的完整请求 URL。
    /// </summary>
    public static string BuildAuthUrl(string host, string path, string apiKey, string apiSecret, DateTime? dateTime = null)
    {
        var date = (dateTime ?? DateTime.UtcNow).ToString("r");
        var signatureOrigin = $"host: {host}\ndate: {date}\nPOST {path} HTTP/1.1";

        string signature;
        using (var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(apiSecret)))
        {
            signature = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(signatureOrigin)));
        }

        var authorization = Convert.ToBase64String(Encoding.UTF8.GetBytes(
            $"api_key=\"{apiKey}\", algorithm=\"hmac-sha256\", headers=\"host date request-line\", signature=\"{signature}\""));

        var queryParams = HttpUtility.ParseQueryString(string.Empty);
        queryParams["host"] = host;
        queryParams["date"] = date;
        queryParams["authorization"] = authorization;

        return $"https://{host}{path}?{queryParams}";
    }

    private IActionResult HandleXfyunError(int errorCode)
    {
        return errorCode switch
        {
            10105 => BadRequest(new { code = errorCode, message = "未上传图片文件" }),
            10106 => BadRequest(new { code = errorCode, message = "不支持的图片格式" }),
            10107 => BadRequest(new { code = errorCode, message = "图片大小超过5MB限制" }),
            10108 => BadRequest(new { code = errorCode, message = "图片解码失败" }),
            10109 => BadRequest(new { code = errorCode, message = "OCR服务调用失败" }),
            10201 => BadRequest(new { code = errorCode, message = "参数格式错误" }),
            10202 => BadRequest(new { code = errorCode, message = "无效的API Key" }),
            10203 => BadRequest(new { code = errorCode, message = "API Key已过期" }),
            10204 => BadRequest(new { code = errorCode, message = "API调用频率超限" }),
            10205 => BadRequest(new { code = errorCode, message = "无权限访问该服务" }),
            10206 => BadRequest(new { code = errorCode, message = "API调用次数不足" }),
            10207 => BadRequest(new { code = errorCode, message = "服务未开通" }),
            10301 => StatusCode(500, new { code = errorCode, message = "OCR引擎内部错误" }),
            10302 => StatusCode(500, new { code = errorCode, message = "OCR任务超时" }),
            10303 => StatusCode(500, new { code = errorCode, message = "OCR任务排队超时" }),
            10401 => StatusCode(500, new { code = errorCode, message = "识别结果处理失败" }),
            10402 => StatusCode(500, new { code = errorCode, message = "结果格式转换失败" }),
            _ => StatusCode(500, new { code = errorCode, message = "未知错误" })
        };
    }
}
