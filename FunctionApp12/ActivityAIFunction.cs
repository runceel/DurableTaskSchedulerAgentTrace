using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;
using Microsoft.Extensions.AI;
using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FunctionApp12;

/// <summary>
/// Durable Functions の Activity メソッドを Microsoft.Extensions.AI の "ツール" (Function Calling) として
/// LLM に公開するためのメタデータ (JSON Schema 等) を生成・保持し、Orchestrator 上で実行可能な <see cref="AITool"/> に変換します。
/// </summary>
/// <remarks>
/// <list type="number">
/// <item><description>反射によりメソッド シグネチャからパラメータ / 戻り値の JSON Schema を構築</description></item>
/// <item><description>Orchestrator 実行中は実際に Activity を呼び出す <see cref="AITool"/> を生成</description></item>
/// <item><description>Orchestrator 外 (シリアライズ等) では宣言のみの <see cref="AIFunctionDeclaration"/> を生成</description></item>
/// </list>
/// </remarks>
public class ActivityAIFunction
{
    /// <summary>Activity 引数の JSON Schema。</summary>
    public JsonElement JsonSchema { get; private set; }
    /// <summary><c>FunctionAttribute.Name</c> から取得した Functions 上の関数名。</summary>
    public string Name { get; private set; }
    /// <summary><c>[ActivityTrigger]</c> が付与されたパラメータ名。引数抽出に利用。</summary>
    public string ParameterName { get; private set; }
    /// <summary><c>DescriptionAttribute</c> 由来の説明文。LLM への tool 説明。</summary>
    public string Description { get; private set; }
    /// <summary>戻り値の JSON Schema (void の場合は null)。</summary>
    public JsonElement? ReturnJsonSchema { get; private set; }

    /// <summary>
    /// Activity メソッド (<see cref="MethodInfo"/>) を解析し、tool 呼び出しに必要なメタデータを生成します。
    /// </summary>
    /// <param name="activityFunction">Durable Activity 関数のメソッド情報。</param>
    /// <exception cref="InvalidOperationException">必要な属性またはパラメータが見つからない場合。</exception>
    public ActivityAIFunction(MethodInfo activityFunction)
    {
        Name = activityFunction.GetCustomAttribute<FunctionAttribute>()?.Name ?? throw new InvalidOperationException();
        var activityTriggerParameter = activityFunction.GetParameters().First(x => x.GetCustomAttribute<ActivityTriggerAttribute>() is not null);
        ParameterName = activityTriggerParameter.Name ?? throw new InvalidOperationException();
        // Microsoft.Extensions.AI ユーティリティを利用して JSON Schema を生成。
        JsonSchema = AIJsonUtilities.CreateFunctionJsonSchema(activityFunction);
        Description = activityFunction.GetCustomAttribute<DescriptionAttribute>()?.Description ?? string.Empty;
        ReturnJsonSchema = AIJsonUtilities.CreateJsonSchema(activityFunction.ReturnType);
    }

    /// <summary>
    /// JSON シリアライズ / デシリアライズ用コンストラクタ。
    /// </summary>
    [JsonConstructor]
    public ActivityAIFunction(
        JsonElement jsonSchema,
        string name,
        string parameterName,
        string description,
        JsonElement? returnJsonSchema)
    {
        JsonSchema = jsonSchema;
        Name = name;
        ParameterName = parameterName;
        Description = description;
        ReturnJsonSchema = returnJsonSchema;
    }

    /// <summary>
    /// Orchestrator の <see cref="TaskOrchestrationContext"/> の有無に応じ、実行可能な <see cref="AITool"/> 又は宣言のみの tool を返します。
    /// </summary>
    /// <param name="context">Durable Orchestrator コンテキスト。null の場合は実行不能 (宣言のみ)。</param>
    /// <returns><see cref="AITool"/> 実装。</returns>
    public AITool ToAITool(TaskOrchestrationContext? context)
    {
        if (context is null)
        {
            // 実行コンテキストが無い場合は宣言のみ (呼び出しは行われない) のダミーを返却。
            return new DummyAIFunction(Name, JsonSchema, Description, ReturnJsonSchema);
        }

        // Orchestrator からの tool 呼び出し時には Durable の Activity 実行へ委譲するラッパを返す。
        return new AIActivityFunction(context, Name, ParameterName, JsonSchema, Description, ReturnJsonSchema);
    }

    /// <summary>
    /// Orchestrator 上で Activity を呼び出すための実行可能 AI ツール実装。
    /// </summary>
    class AIActivityFunction(
        TaskOrchestrationContext context,
        string name,
        string parameterName,
        JsonElement jsonSchema,
        string description,
        JsonElement? returnJsonSchema) : AIFunction
    {
        /// <inheritdoc />
        public override string Name => name;
        /// <inheritdoc />
        public override JsonElement JsonSchema => jsonSchema;
        /// <inheritdoc />
        public override string Description => description;
        /// <inheritdoc />
        public override JsonElement? ReturnJsonSchema => returnJsonSchema;
        /// <inheritdoc />
        protected async override ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
        {
            // LLM から渡された arguments からパラメータ名で値を取得し、Activity をスケジュール。
            return await context.CallActivityAsync<object?>(name, arguments[parameterName]);
        }
    }

    /// <summary>
    /// Orchestrator コンテキストが無い状況用の宣言専用 AI ツール実装。
    /// </summary>
    class DummyAIFunction(
        string name,
        JsonElement jsonSchema,
        string description,
        JsonElement? returnJsonSchema) : AIFunctionDeclaration
    {
        /// <inheritdoc />
        public override string Name => name;
        /// <inheritdoc />
        public override JsonElement JsonSchema => jsonSchema;
        /// <inheritdoc />
        public override string Description => description;
        /// <inheritdoc />
        public override JsonElement? ReturnJsonSchema => returnJsonSchema;
    }
}
