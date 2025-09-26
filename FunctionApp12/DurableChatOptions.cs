using Microsoft.DurableTask;
using Microsoft.Extensions.AI;
using System.Text.Json.Serialization;

namespace FunctionApp12;

/// <summary>
/// Durable Orchestrator 内で IChatClient を利用するための拡張 <see cref="ChatOptions"/>。
/// Activity ベースの AI ツール (<see cref="ActivityAIFunction"/>) を <see cref="AITool"/> に変換して <see cref="ChatOptions.Tools"/> に反映します。
/// </summary>
public class DurableChatOptions(TaskOrchestrationContext? context) : ChatOptions
{
    /// <summary>
    /// Orchestrator の <see cref="TaskOrchestrationContext"/>。Activity 呼び出し可能かを判定するために利用。
    /// null の場合はツールは Dummy 宣言として扱われます。
    /// </summary>
    public TaskOrchestrationContext? Context => context;

    // Orchestrator / Activity 変換用に保持する Activity ベースのツール一覧。
    // Setter で Microsoft.Extensions.AI の Tools プロパティへ AIFunction / AITool へ変換した配列をセットする。
    private ActivityAIFunction[] _activityAIFunctions = Array.Empty<ActivityAIFunction>();

    /// <summary>
    /// Orchestrator / Activity 化される AI ツール定義一覧。設定時に <see cref="ChatOptions.Tools"/> へ反映されます。
    /// </summary>
    public ActivityAIFunction[] ActivityAIFunctions 
    { 
        get => _activityAIFunctions; 
        set
        {
            _activityAIFunctions = value ?? Array.Empty<ActivityAIFunction>();
            // Context が null の場合はダミー (宣言のみ) のツール、ある場合は Orchestrator 経由で Activity 呼び出し可能なツールとして構築。
            Tools = _activityAIFunctions.Select(f => f.ToAITool(Context)).ToArray();
        }
    }

    /// <summary>
    /// JSON 逆シリアライズ用のパラメータレス コンストラクタ。
    /// </summary>
    [JsonConstructor]
    private DurableChatOptions() : this(null)
    {
    }
}
