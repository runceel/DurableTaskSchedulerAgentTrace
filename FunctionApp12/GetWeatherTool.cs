using Microsoft.Azure.Functions.Worker;
using System.ComponentModel;

namespace FunctionApp12;

/// <summary>
/// 現在の天気を取得する (想定) Durable Activity。LLM の tool 呼び出し用に公開されるサンプル実装。
/// </summary>
public class GetWeatherTool
{
    /// <summary>
    /// 指定された場所の天気を返します (サンプルのため固定メッセージ)。
    /// </summary>
    /// <param name="location">天気を取得したい場所。</param>
    /// <returns>場所に関する天気説明テキスト。</returns>
    [Function(nameof(GetWeatherTool))]
    [Description("Get the current weather for a given location.")]
    public string Run(
        [ActivityTrigger]
        [Description("Location to get the weather for.")]
        string location)
    {
        return $"{location} は晴れでお出かけ日和です。気温は 27 度です。";
    }
}
