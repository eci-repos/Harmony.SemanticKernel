using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

// -------------------------------------------------------------------------------------------------
namespace Harmony.SemanticKernel.Core;

/// <summary>
/// Write to Kernel Console and in this case the System.Console.
/// </summary>
public class KernelIO : IKernelIO
{
   private static readonly object _lockObject = new();
   private static readonly Lazy<KernelIO> _console = new(() => new KernelIO());
   private static readonly Lazy<KernelErrorIO> _error = new(() => new KernelErrorIO());

   public static IKernelIO Console => _console.Value;
   public static IKernelIO Error => _error.Value;
   public static IKernelIO Log => _error.Value;

   public KernelIO()
   {
      System.Console.OutputEncoding = Encoding.UTF8;
   }

   public void Write(string message)
   {
      lock (_lockObject)
      {
         System.Console.WriteLine(message);
      }
      return;
   }

   public void WriteLine(string? message = null)
   {
      System.Console.WriteLine(message == null ? String.Empty : message);
      return;
   }

}

public class KernelErrorIO : IKernelIO
{

   public static KernelIO _console { get; } = new KernelIO();

   public static IKernelIO Error => _console;

   public KernelErrorIO()
   {
      System.Console.OutputEncoding = Encoding.UTF8;
   }

   public void Write(string message)
   {
      System.Console.Error.WriteLine(message);
      return;
   }

   public void WriteLine(string? message = null)
   {
      var messageToWrite = message == null ? String.Empty : message;
      System.Console.Error.WriteLine(messageToWrite);
      return;
   }

}
