using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using OllamaSharp.Models;
using Qdrant.Client;
using System.Net;
using System.Text.Json;

// -------------------------------------------------------------------------------------------------
namespace Harmony.SemanticKernel.Core;

/// <summary>
/// Kernel Instance helper.
/// </summary>
public class KernelHost : IKernelHost
{

   #region -- 1.00 - Members

   private readonly ILogger<KernelHost> _logger;

   private ChatHistory _chatHistory = new ChatHistory();
   private Kernel _kernel;
   private object? _config;

   public Kernel Instance
   {
      get
      {
         if (_kernel == null)
            throw new InvalidOperationException("Kernel instance is not initialized.");
         return _kernel;
      }
   }

   public object? Config
   {
      get { return _config; }
   }

   public ChatHistory ChatHistory
   {
      get { return _chatHistory; }
   }

   #endregion
   #region -- 1.50 - Constructors

   /// <summary>
   /// Kernel instance constructor.
   /// </summary>
   /// <param name="config">configuration/settings based on KernelModelConfig</param>
   public KernelHost(object? config, ILogger<KernelHost>? logger = null)
   {

      // Use a NullLogger if no logger is provided
      _logger = logger == null ?
         Microsoft.Extensions.Logging.Abstractions.NullLogger<KernelHost>.Instance : logger;

      _config = config ?? ProviderInfo.GetDefaultConfiguration();
      if (_config is not ProviderConfig providerConfig)
         throw new ArgumentException("Config must be of type ProviderConfig", nameof(_config));

      _logger.LogInformation("Registering {Provider} chat completion service",
         providerConfig.Model.ModelProvider);
      _kernel = PrepareKernel(providerConfig);
   }

   #endregion
   #region -- 4.00 - Services Accessors

   /// <summary>
   /// Retrieves an instance of an embedding generator for generating embeddings
   /// from string inputs.
   /// </summary>
   /// <remarks>The returned embedding generator is resolved from the underlying dependency 
   /// injection    /// container. Ensure that the required service is registered before calling
   /// this method.</remarks>
   /// <returns>An implementation of <see cref="IEmbeddingGenerator{TInput, TEmbedding}"/>
   /// where the input type is <see
   /// cref="string"/> and the embedding type is <see cref="Embedding{T}"/> 
   /// with <see cref="float"/> values.</returns>
   public IEmbeddingGenerator<string, Embedding<float>> GetEmbeddingGenerator()
   {
      return _kernel.GetRequiredService<IEmbeddingGenerator<string, Embedding<float>>>();
   }

   /// <summary>
   /// Retrieves an instance of the <see cref="IChatCompletionService"/> from the service container.
   /// </summary>
   /// <remarks>The returned service instance is resolved using the dependency injection container. 
   /// Ensure that the service  is registered in the container before calling this method.</remarks>
   /// <returns>An instance of <see cref="IChatCompletionService"/>. This instance is resolved from 
   /// the service container.</returns>
   public IChatCompletionService GetChatService()
   {
      return _kernel.GetRequiredService<IChatCompletionService>();
   }

   #endregion
   #region -- 4.00 - Support Plugin Functions

   /// <summary>
   /// Get a function from a plugin by name.
   /// </summary>
   /// <param name="pluginName">plugin name</param>
   /// <param name="functionName">function name</param>
   /// <returns>function instance</returns>
   public KernelFunction? GetFunction(string pluginName, string functionName)
   {
      KernelFunction? func = null;
      if (_kernel.Plugins.TryGetFunction(pluginName, functionName, out func))
         return func;
      return null;
   }

   /// <summary>
   /// Returns a rewrite function that can be used to create a function that rewrites text to be.
   /// </summary>
   /// <param name="prompt">optional prompt to use (default: null)</param>
   /// <returns>rewrite function is returned</returns>
   public KernelFunction GetRewriteFunction(string? prompt = null)
   {
      if (String.IsNullOrWhiteSpace(prompt))
      {
         prompt = """
            You are a helpful editor.
            Rewrite the following text to be clear and concise. {{$input}}
            """;
      }

      var func = _kernel.CreateFunctionFromPrompt(
         promptTemplate: prompt,
         functionName: "rewrite");
      _kernel.Plugins.AddFromFunctions("writing", new[] { func });
      return func;
   }

   #endregion
   #region -- 4.00 - Prepare Kernel Host/Kernel

   /// <summary>
   /// Prepare a KernelHost instance using the provided configuration.
   /// </summary>
   /// <param name="config">provided configuration</param>
   /// <returns>instance of KernelHost is returned</returns>
   public static KernelHost PrepareKernelHost(ProviderConfig? config)
   {
      return new KernelHost(config);
   }

   /// <summary>
   /// Creates a KernelHost instance based on the provided configuration.
   /// </summary>
   /// <param name="config">configuration to be used</param>
   /// <returns>Instance of KernelHost is returned</returns>
   public static async Task<KernelHost> PrepareKernelHostAsync(object config)
   {
      var host = new KernelHost(config);
      await Task.CompletedTask;
      return host;
   }

   /// <summary>
   /// Using given configuration details build a kernel instance.
   /// </summary>
   /// <remarks>This method sets up the necessary components for context-based searches, 
   /// including a connection to a Qdrant vector store and integration with Ollama for chat 
   /// completions and embedding generation. The Qdrant client defaults to  localhost:6333 unless 
   /// otherwise specified in the <paramref name="config"/>The following components are configured: 
   /// <list type="bullet">
   ///    <item><description>Qdrant vector store for storing and retrieving embeddings.
   ///       </description>
   ///    </item>
   ///    <item><description>Ollama chat completion for generating conversational responses.
   ///       </description></item> 
   ///    <item><description>Ollama embedding generator for creating vector embeddings.
   ///       </description></item>
   /// </list>
   /// </remarks>
   /// <param name="config">The configuration settings used to initialize the context search 
   /// manager, including model endpoints, embedding models, and vector store connection details.
   /// </param>
   /// <returns>instance of kernel returned</returns>
   public static Kernel PrepareKernel(ProviderConfig? config)
   {
      // Are we have been given a config info?
      if (config == null)
      {
         config = ProviderInfo.GetDefaultConfiguration();
         if (config == null)
            throw new InvalidOperationException(
               "No valid configuration found to build the kernel instance.");
      }

      // Build kernel with Ollama chat + embeddings
      IKernelBuilder builder = Kernel.CreateBuilder();

      // Chat completion 
      if (config.ModelNeeded)
      {
         ArgumentException.ThrowIfNullOrEmpty(
            config.Model.ChatModel, nameof(config.Model.ChatModel));
         ArgumentNullException.ThrowIfNull(config.Model.Endpoint, nameof(config.Model.Endpoint));

         switch (config.Model.ModelProvider)
         {
            case ModelProvider.Ollama:
               builder.AddOllamaChatCompletion(
                  modelId: config.Model.ChatModel,
                  endpoint: new Uri(config.Model.Endpoint),
                  serviceId: config.ServiceId);
               break;
            case ModelProvider.FoundryLocal:
               builder.AddOpenAIChatCompletion(
                  modelId: config.Model.ChatModel,
                  endpoint: new Uri(config.Model.Endpoint),
                  apiKey: null,
                  serviceId: config.ServiceId);
               break;
            case ModelProvider.OpenAI:
               builder.AddOpenAIChatCompletion(
                  modelId: config.Model.ChatModel,
                  endpoint: new Uri(config.Model.Endpoint),
                  apiKey: config.Model.ApiKey,
                  serviceId: config.ServiceId);
               break;
            default:
               break;
         }
      }

      // Embeddings
      if (config.EmbeddingsNeeded)
      {
         switch (config.Embedding.EmbeddingProvider)
         {
            case ModelProvider.Ollama:
               if (string.IsNullOrWhiteSpace(config.Embedding.EmbeddingModel))
                  throw new InvalidOperationException(
                     "EmbeddingModel must not be null or empty for Ollama embedding generator.");
               builder.AddOllamaEmbeddingGenerator(
                  modelId: config.Embedding.EmbeddingModel!,
                  endpoint: new Uri(config.Embedding.Endpoint));
               break;
            default:
               break;
         }
      }

      // Register Qdrant Vector Store
      if (config.MemoryStoreNeeded)
      {
         // Qdrant connection (defaults to localhost:6333; add API key/URI if needed)
         var qdrantClient = new QdrantClient(
            host: config.Store.StoreHost, port: config.Store.StorePort);

         builder.Services.AddSingleton(qdrantClient);
         builder.Services.AddQdrantVectorStore(); // DI extension from SK Qdrant connector
      }
      
      var kernel = builder.Build();

      return kernel;
   }

   #endregion
   #region -- 4.00 - Support Workflow Execution

   /// <summary>
   /// Executes a workflow based on the provided payload and returns the result.
   /// </summary>
   /// <remarks>The method currently supports the "draft-and-rewrite" workflow, which generates a 
   /// draft based on  a topic and rewrites it in a specified style. If the "inputs" property is 
   /// provided in the payload, it may include the following: 
   ///    <list type="bullet">
   ///       <item>
   ///          <description> <c>topic</c>: A string representing the topic for the draft. 
   ///             Defaults to "a note" if not provided.
   ///          </description>
   ///       </item>
   ///       <item>
   ///          <description> <c>style</c>: A string specifying the writing style 
   ///             (e.g., "concise and friendly"). Defaults to  "concise and friendly" if not
   ///             provided.
   ///          </description>
   ///       </item>
   ///    </list>
   /// If the workflow name is not recognized, the method returns a failure result with an 
   /// appropriate  error message.
   /// </remarks>
   /// <param name="payload">A <see cref="JsonDocument"/> containing the workflow definition.
   /// The payload must include a  "name" property specifying the workflow to execute, and may 
   /// include additional properties  required by the workflow.</param>
   /// <param name="ct">A <see cref="CancellationToken"/> that can be used to cancel the operation.
   /// </param>
   /// <returns>A <see cref="RequestResult"/> containing the outcome of the workflow execution. 
   /// If the workflow  is successfully executed, the result includes the workflow output. 
   /// If the workflow name is  unrecognized, the result indicates failure.</returns>
   private async Task<RequestResult> ExecuteWorkflowInternal(
      JsonDocument payload, CancellationToken ct)
   {
      var root = payload.RootElement;
      if (!root.TryGetProperty("name", out var nameEl) || nameEl.GetString() is not { } name)
      {
         return RequestResult.Fail("Workflow 'name' property is required");
      }

      var inputs = root.TryGetProperty("inputs", out var inp) ? inp : default;

      switch (name)
      {
         case "draft-and-rewrite":
            // inputs: { topic: string, style?: string }
            var topic = root.TryGetProperty("topic", out var topicEl) ? 
               topicEl.GetString() : "a note";
            var style = root.TryGetProperty("style", out var styleEl) ? 
               styleEl.GetString() : "concise and friendly";
            var maxToks = payload.RootElement.TryGetProperty("max_tokens", out var mtEl) ? 
               mtEl.GetInt32() : (int?)null;

            var chat = _kernel.GetRequiredService<IChatCompletionService>();
            var history = new ChatHistory();

            history.AddSystemMessage($"Write a short draft about the topic in a {style} style.");
            history.AddUserMessage(topic!);

            PromptExecutionSettings? settings = null; // optional

            if (maxToks.HasValue)
               settings = new OpenAIPromptExecutionSettings { MaxTokens = maxToks };

            var draft = await chat.GetChatMessageContentAsync(history, settings, _kernel, ct);

            var rewriter = _kernel.Plugins["writing"];
            var rewritten = await _kernel.InvokeAsync(
               rewriter["rewrite"], new() { ["input"] = draft.Content ?? string.Empty }, ct);

            return RequestResult.Okey(new
            {
               draft = draft.Content,
               final = rewritten.ToString()
            });

         default:
            return RequestResult.Fail($"Unknown workflow: {name}");
      }
   }

   public async Task<RequestResult> RunWorkflowAsync(JsonDocument payload, CancellationToken ct)
   {
      try
      {
         // Your existing workflow logic
         return await ExecuteWorkflowInternal(payload, ct);
      }
      catch (Exception ex)
      {
         _logger.LogError(ex, "Workflow execution failed");
         return RequestResult.Fail($"Workflow execution failed: {ex.Message}");
      }
   }

   #endregion
   #region -- 4.00 - Chat Message Content Helper

   /// <summary>
   /// Get Chat Message Content Async.
   /// </summary>
   /// <param name="query">submitted query</param>
   /// <param name="executionSettings">(optional) execution settings</param>
   /// <param name="cancellationToken">(optional) cancellation token</param>
   /// <returns></returns>
   public async Task<string> GetChatMessageContentAsync(
      string query,
      PromptExecutionSettings? executionSettings = null,
      CancellationToken cancellationToken = default)
   {
      _chatHistory.AddUserMessage(query);
      var chatService = GetChatService();
      var response = await chatService.GetChatMessageContentAsync(
         query,
         executionSettings,
         _kernel,
         cancellationToken);
      return response.Content ?? string.Empty;
   }

   #endregion

}

