using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

// -------------------------------------------------------------------------------------------------
namespace Harmony.SemanticKernel.Core;

public interface IKernelIO
{
   void Write(string message);
   void WriteLine(string? message = null);
}

