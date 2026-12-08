using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    internal sealed class HybridCLRObfuzIncrementalExecutionTrace
    {
        private const string DebugFlag = "<color=cyan>[Obfuz]</color>";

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

        internal void LogUnchangedBinding()
        {
            Debug.Log(
                $"{DebugFlag} Incremental execution trace: " +
                "BuildPipeline.BuildPlayer calls=0.");
        }
    }
}
