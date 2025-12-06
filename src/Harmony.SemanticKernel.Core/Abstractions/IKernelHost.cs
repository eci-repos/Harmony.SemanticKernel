using Microsoft.SemanticKernel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

// -------------------------------------------------------------------------------------------------
namespace Harmony.SemanticKernel.Core;

// Create proper interfaces for better testability and extensibility
public interface IKernelHost
{
   Kernel Instance { get; }
   Task<RequestResult> RunWorkflowAsync(JsonDocument payload, CancellationToken ct);
}

