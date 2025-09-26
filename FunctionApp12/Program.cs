using Azure.AI.OpenAI;
using Azure.Identity;
using FunctionApp12;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = FunctionsApplication.CreateBuilder(args);

// 共通サービス (Observability など) を追加するカスタム拡張。
builder.AddServiceDefaults();

// Isolated Worker v4+ の Web 機能 (HTTP トリガー) を有効化。
builder.ConfigureFunctionsWebApplication();

// Application Insights を有効化。
builder.Services
    .AddApplicationInsightsTelemetryWorkerService()
    .ConfigureFunctionsApplicationInsights();

// IChatClient をキー付きサービスとして登録。
// DurableChatClient -> Activity (ChatClientActivity) -> ここで登録した実体 (AzureOpenAIClient のラッパ) の順で呼び出される。
builder.Services.AddKeyedChatClient(nameof(ChatClientActivity), sp =>
{
    var aoaiEndpoint = sp.GetRequiredService<IConfiguration>()["AOAI_ENDPOINT"];
    // Managed Identity / 開発環境資格情報を利用して Azure OpenAI に接続。
    var aoaiClient = new AzureOpenAIClient(new(aoaiEndpoint), new DefaultAzureCredential());
    // 指定モデル (例: gpt-5) の ChatClient を IChatClient へ変換。
    return aoaiClient.GetChatClient("gpt-5").AsIChatClient();
});

builder.Build().Run();
