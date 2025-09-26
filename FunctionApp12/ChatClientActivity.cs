using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace FunctionApp12;

/// <summary>
/// IChatClient 実装を Durable Functions Activity として呼び出すためのラッパ Activity。
/// Orchestrator からの LLM 呼び出しは決定性保持のため必ず本 Activity 経由で行われます。
/// </summary>
public class ChatClientActivity([FromKeyedServices(nameof(ChatClientActivity))] IChatClient chatClient)
{
    /// <summary>
    /// LLM 応答を取得する Activity 実装。
    /// </summary>
    /// <param name="args">チャット メッセージとオプション。</param>
    [Function(nameof(ChatClientActivity))]
    public async Task<ChatResponse> GetResponseAsync(
        [ActivityTrigger] GetResponseArguments args) =>
        await chatClient.GetResponseAsync(args.Messages, args.ChatOptions);
}

/// <summary>
/// Chat Activity へ引き渡すメッセージとオプションをまとめた引数レコード。
/// </summary>
/// <param name="Messages">送信するメッセージ列。</param>
/// <param name="ChatOptions">Durable 用チャット オプション。</param>
public record GetResponseArguments(IEnumerable<ChatMessage> Messages, DurableChatOptions? ChatOptions = null);

/// <summary>
/// Orchestrator 上で直接 LLM 呼び出しを行わず、Activity 経由で IChatClient を実行するためのプロキシ実装。
/// </summary>
public class DurableChatClient(TaskOrchestrationContext context) : IChatClient
{
    /// <summary>Activity 呼び出し時のデフォルト リトライ ポリシー。</summary>
    private static readonly TaskOptions DefaultTaskOptions = new()
    {
        Retry = new RetryPolicy(5, TimeSpan.FromSeconds(1), 1, TimeSpan.FromSeconds(60)),
    };

    /// <inheritdoc />
    public void Dispose() { }

    /// <inheritdoc />
    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, DurableChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        return ((IChatClient)this).GetResponseAsync(messages, options, cancellationToken);
    }

    /// <inheritdoc />
    async Task<ChatResponse> IChatClient.GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (options is not DurableChatOptions durableChatOptions)
        {
            throw new ArgumentException("options must be of type DurableChatOptions", nameof(options));
        }

        if (durableChatOptions is { Context: null })
        {
            throw new ArgumentException("DurableChatOptions.Context must be set", nameof(options));
        }

        return await context.CallActivityAsync<ChatResponse>(
            nameof(ChatClientActivity),
            new GetResponseArguments(messages, durableChatOptions),
            DefaultTaskOptions);
    }

    /// <inheritdoc />
    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    /// <inheritdoc />
    IAsyncEnumerable<ChatResponseUpdate> IChatClient.GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException();
    }
}
