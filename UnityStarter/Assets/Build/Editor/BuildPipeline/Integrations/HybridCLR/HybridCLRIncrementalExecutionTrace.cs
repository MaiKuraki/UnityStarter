using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    internal sealed class HybridCLRIncrementalExecutionTrace
    {
        private const string DebugFlag = "<color=cyan>[HybridCLR]</color>";

        private readonly List<string> operations = new List<string>(8);

        internal void Add(string operation)
        {
            if (string.IsNullOrWhiteSpace(operation))
            {
                throw new ArgumentException(
                    "An incremental execution operation is required.",
                    nameof(operation));
            }

            operations.Add(operation);
        }

        internal void LogCompleted()
        {
            var builder = new StringBuilder(256);
            builder.Append(DebugFlag);
            builder.Append(" Incremental execution completed without BuildPipeline.BuildPlayer calls=0 operations=[");
            for (int index = 0; index < operations.Count; index++)
            {
                if (index > 0)
                {
                    builder.Append(',');
                }

                builder.Append(operations[index]);
            }

            builder.Append(']');
            Debug.Log(builder.ToString());
        }

        internal void LogFailed(Exception exception)
        {
            var builder = new StringBuilder(384);
            builder.Append(DebugFlag);
            builder.Append(" Incremental execution failed without BuildPipeline.BuildPlayer calls=0 operations=[");
            for (int index = 0; index < operations.Count; index++)
            {
                if (index > 0)
                {
                    builder.Append(',');
                }

                builder.Append(operations[index]);
            }

            builder.Append("] error=");
            builder.Append(
                BuildResultEvidencePolicy.NormalizeDiagnosticText(
                    exception?.Message));
            Debug.LogError(builder.ToString());
        }
    }
}
