using Newtonsoft.Json;

namespace XfyunOcr.Api.Models;

public class XfyunOcrException : Exception
{
    public int ErrorCode { get; }

    public XfyunOcrException(int errorCode, string message)
        : base(message)
    {
        ErrorCode = errorCode;
    }
}

public class XfyunApiResponse
{
    [JsonProperty("header")]
    public ResponseHeader Header { get; set; }

    [JsonProperty("payload")]
    public ResponsePayload Payload { get; set; }
}

public class ResponseHeader
{
    [JsonProperty("code")]
    public int Code { get; set; }

    [JsonProperty("message")]
    public string Message { get; set; }

    [JsonProperty("sid")]
    public string Sid { get; set; }
}

public class ResponsePayload
{
    [JsonProperty("result")]
    public XfyunOcrResponse Result { get; set; }
}

public class XfyunOcrResponse
{
    [JsonProperty("pages")]
    public List<Page> Pages { get; set; }

    [JsonProperty("encoding")]
    public string Encoding { get; set; }

    [JsonProperty("compress")]
    public string Compress { get; set; }

    [JsonProperty("format")]
    public string Format { get; set; }

    [JsonProperty("status")]
    public int Status { get; set; }

    [JsonProperty("seq")]
    public int Seq { get; set; }

    [JsonProperty("text")]
    public string Text { get; set; }
}

public class Page
{
    [JsonProperty("lines")]
    public List<Line> Lines { get; set; }
}

public class Line
{
    [JsonProperty("content")]
    public string Content { get; set; }

    [JsonProperty("confidence")]
    public double Confidence { get; set; }

    [JsonProperty("bounding_box")]
    public List<Point> BoundingBox { get; set; }

    [JsonProperty("table")]
    public Table Table { get; set; }
}

public class Table
{
    [JsonProperty("cells")]
    public List<Cell> Cells { get; set; }
}

public class Cell
{
    [JsonProperty("content")]
    public string Content { get; set; }

    [JsonProperty("row_start")]
    public int RowStart { get; set; }

    [JsonProperty("row_end")]
    public int RowEnd { get; set; }

    [JsonProperty("col_start")]
    public int ColStart { get; set; }

    [JsonProperty("col_end")]
    public int ColEnd { get; set; }
}

public class Point
{
    [JsonProperty("x")]
    public int X { get; set; }

    [JsonProperty("y")]
    public int Y { get; set; }
}
