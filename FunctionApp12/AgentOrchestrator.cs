using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.DurableTask;
using Microsoft.DurableTask.Client;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace FunctionApp12;

/// <summary>
/// Durable Functions のオーケストレーターで Microsoft.Extensions.AI を用いた LLM + Tool Calling (Activity 呼び出し) を実装するサンプル。
/// 決定性を維持しつつ Activity 経由で外部 I/O (LLM 呼び出し) を行います。
/// </summary>
public class AgentOrchestrator
{
    /// <summary>
    /// Orchestrator 関数本体。ユーザー入力を受け取り、LLM 応答 (必要に応じて Activity でツール呼び出し) を生成して最終テキストを返します。
    /// </summary>
    /// <param name="context">Durable Orchestration の実行コンテキスト。</param>
    /// <returns>LLM が最終的に生成した応答テキスト。</returns>
    [Function(nameof(AgentOrchestrator))]
    public async Task<string> RunOrchestrator(
        [OrchestrationTrigger] TaskOrchestrationContext context)
    {
        ILogger logger = context.CreateReplaySafeLogger(nameof(AgentOrchestrator));

        // Activity 関数 (GetWeatherTool.Run) から AI ツール呼び出しに利用する JSON Schema / メタデータを生成するヘルパー。
        // ActivityAIFunction は Activity メソッドのシグネチャを解析し LLM に渡す関数呼び出し仕様 (tool) を構築します。
        var aiFunction = new ActivityAIFunction(typeof(GetWeatherTool).GetMethod("Run")!);

        // DurableChatClient は Orchestrator から直接 AI / ネットワークを呼ばず、
        // ChatClientActivity (Activity) を経由して IChatClient を実行するためのプロキシです。
        // UseFunctionInvocation で自動的にツール呼び出しを行うようにします。
        var chatClient = new DurableChatClient(context)
            .AsBuilder()
            .UseFunctionInvocation() // LLM が tool 呼び出しを提案できるようにする
            .Build();

        // LLM へのプロンプト (System + User) を構築。
        // User メッセージは HTTP トリガーから渡された入力文字列 (context.GetInput<string>())。
        var response = await chatClient.GetResponseAsync([
            new(ChatRole.System, "You are a helpful assistant."),
            new(ChatRole.User, context.GetInput<string>())],
            new DurableChatOptions(context)
            {
                // Auto: LLM 側が必要と判断した場合に tool 呼び出しを挿入できる。
                ToolMode = ChatToolMode.Auto,
                // Orchestrator から利用可能な Activity ベースのツール一覧を提供。
                ActivityAIFunctions = [ aiFunction ],
            });

        // ChatResponse から最終テキストを返す。 (tool 呼び出し結果が反映された後の最終応答)
        return response.Text;
    }

    /// <summary>
    /// Orchestrator を起動する HTTP トリガー。インスタンス ID を含むステータス確認用レスポンスを返します。
    /// </summary>
    /// <param name="req">HTTP リクエスト (message クエリで入力を受け取る)。</param>
    /// <param name="client">Durable クライアント。</param>
    /// <param name="executionContext">関数実行コンテキスト。</param>
    /// <returns>ステータス エンドポイント URL 群を含む HTTP 応答。</returns>
    [Function("AgentOrchestrator_HttpStart")]
    public async Task<HttpResponseData> HttpStart(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", "post")] HttpRequestData req,
        [DurableClient] DurableTaskClient client,
        FunctionContext executionContext)
    {
        ILogger logger = executionContext.GetLogger("AgentOrchestrator_HttpStart");

        // Orchestrator へ渡す初期入力はクエリパラメータ "message"。
        string instanceId = await client.ScheduleNewOrchestrationInstanceAsync(
            nameof(AgentOrchestrator),
            req.Query.Get("message"));

        logger.LogInformation("Started orchestration with ID = '{instanceId}'.", instanceId);

        // Durable Functions 既定のステータス確認エンドポイント群 (statusQueryGetUri など) を含む応答を生成。
        return await client.CreateCheckStatusResponseAsync(req, instanceId);
    }
}

