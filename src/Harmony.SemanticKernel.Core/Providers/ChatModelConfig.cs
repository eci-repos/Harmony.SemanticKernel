using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

// -------------------------------------------------------------------------------------------------
namespace Harmony.SemanticKernel.Core;

public class ChatModelConfig
{
   public const string DEFAULT_MODEL = KernelDefaults.DefaultChatModel;
   public const string DEFAULT_COMPLETION_MODEL = DEFAULT_MODEL;
   public const string DEFAULT_CHAT_MODEL = DEFAULT_MODEL;

   // Model common settings
   public ModelProvider ModelProvider { get; set; } = ModelProvider.Ollama;
   private string _endpoint = String.Empty;
   public string Endpoint
   {
      get => _endpoint;
      set => _endpoint = value ?? throw new ArgumentNullException(nameof(Endpoint));
   }
   public string ApiKey { get; set; } = "ollama";

   /// <summary>
   /// ChatModel (same as CompletionModel) [default:llama3]
   /// </summary>
   public string? ChatModel { get; set; } = DEFAULT_MODEL;

}
