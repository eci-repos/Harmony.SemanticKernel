using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

// -------------------------------------------------------------------------------------------------
namespace Harmony.SemanticKernel.Core;

public interface ITextChunker
{
   IEnumerable<string> TokenAwareChunks(string text, int maxTokens = 320, int overlapTokens = 40);
   IEnumerable<string> ChunkByParagraph(string text, int maxChars = 800);
   // ... other methods
}