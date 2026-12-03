using SqlSugar;

namespace XfyunOcr.Api.Models;

[SugarTable("ocr_question")]
public class OcrQuestionEntity
{
    [SugarColumn(ColumnName = "Id", ColumnDescription = "主键", IsPrimaryKey = true)]
    public string Id { get; set; }

    [SugarColumn(ColumnName = "Question", ColumnDescription = "问题描述")]
    public string Question { get; set; }

    [SugarColumn(ColumnName = "CreateTime", ColumnDescription = "反馈时间")]
    public DateTime CreateTime { get; set; }
}
