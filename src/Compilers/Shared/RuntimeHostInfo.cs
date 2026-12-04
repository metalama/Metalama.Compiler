// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

#nullable enable

using System;
using System.IO;
#if !NET
// On .NET Framework, File.ResolveLinkTarget is provided as an extension member in this namespace
// (see NativeMethods.cs). On .NET it is a native BCL method, so this using is unnecessary there.
using Microsoft.CodeAnalysis.CommandLine;
#endif
using Roslyn.Utilities;

namespace Microsoft.CodeAnalysis
{
    /// <summary>
    /// This type provides information about the runtime which is hosting application. It must be included in a concrete 
    /// target framework to be used.
    /// </summary>
    internal static class RuntimeHostInfo
    {
        internal static bool IsDesktopRuntime => !IsCoreClrRuntime;

        internal static bool IsCoreClrRuntime =>
#if NET
            true;
#else
            false;
#endif

        /// <summary>
        /// Disable JIT tiered compilation on .NET Framework (i.e., keep it enabled on 'dotnet build' but not 'msbuild' which would slow down VS startup perf).
        /// The caller should also check that the environment variable is not already set to avoid overriding user preferences.
        /// </summary>
        internal static bool ShouldDisableTieredCompilation => !IsCoreClrRuntime;

        internal static string DotNetHostExecutableName => $"dotnet{PlatformInformation.ExeExtension}";
        internal const string DotNetRootEnvironmentName = "DOTNET_ROOT";
        internal const string DotNetHostPathEnvironmentName = "DOTNET_HOST_PATH";
        internal const string DotNetExperimentalHostPathEnvironmentName = "DOTNET_EXPERIMENTAL_HOST_PATH";
        internal const string DotNetTieredCompilationEnvironmentName = "DOTNET_TieredCompilation";

        /// <summary>
        /// The <c>DOTNET_ROOT</c> that should be used when launching executable tools. If the return
        /// is non-null then it will be a fully qualified path.
        /// </summary>
        internal static string? GetToolDotNetRoot(IBuildEnvironment buildEnvironment, Action<string, object[]>? logger)
            => GetToolDotNetRoot(GetDotNetHostPath(buildEnvironment), logger);

        internal static string? GetToolDotNetRoot(string dotNetHostPath, Action<string, object[]>? logger)
        {
            if (!Path.IsPathFullyQualified(dotNetHostPath))
            {
                logger?.Invoke("Cannot resolve root as the dotnet path is not fully qualified: {0}", [dotNetHostPath]);
                return null;
            }

            // Resolve symlinks to dotnet
            try
            {
#pragma warning disable RS0030 // Validated as fully qualified above.
                var resolvedPath = File.ResolveLinkTarget(dotNetHostPath, returnFinalTarget: true);
#pragma warning restore RS0030
                if (resolvedPath != null)
                {
                    dotNetHostPath = resolvedPath.FullName;
                }
            }
            catch (Exception ex)
            {
                logger?.Invoke("Failed to resolve symbolic link for dotnet path '{0}': {1}", [dotNetHostPath, ex]);
                return null;
            }

            var directoryName = Path.GetDirectoryName(dotNetHostPath);
            if (string.IsNullOrEmpty(directoryName))
            {
                return null;
            }

            return directoryName;
        }

        /// <summary>
        /// Get the path to the dotnet host executable. The path returned is not guaranteed to be fully qualified.
        /// </summary>
        internal static string GetDotNetHostPath(IBuildEnvironment buildEnvironment)
        {
            if (buildEnvironment.GetEnvironmentVariable(DotNetHostPathEnvironmentName) is { Length: > 0 } pathToDotNet)
            {
                return pathToDotNet;
            }

            if (buildEnvironment.GetEnvironmentVariable(DotNetExperimentalHostPathEnvironmentName) is { Length: > 0 } pathToDotNetExperimental)
            {
                return pathToDotNetExperimental;
            }

            return DotNetHostExecutableName;
        }

        // <Metalama> The dotnet host path is a new parameter, required to pin the runtime of the tool (#239).
        internal static string GetDotNetExecCommandLine(string toolFilePath, string commandLineArguments, string dotNetHostPath) =>
            GetToolFrameworkVersion(dotNetHostPath) is { } frameworkVersion
                ? $@"exec --fx-version {frameworkVersion} ""{toolFilePath}"" {commandLineArguments}"
                : $@"exec ""{toolFilePath}"" {commandLineArguments}";

        /// <summary>
        /// Gets the version of <c>Microsoft.NETCore.App</c> on which <c>dotnet exec</c> must start the compiler, or
        /// <see langword="null"/> to let the host apply the roll-forward policy of the runtimeconfig.json file of the
        /// compiler.
        /// </summary>
        /// <remarks>
        /// <para>
        /// https://github.com/metalama/Metalama.Compiler/issues/239. The .NET SDK starts its own compiler on the runtime of
        /// the SDK, because the compiler of the SDK targets that runtime. The compiler of Metalama.Compiler targets net10.0
        /// with <c>rollForward: Major</c>, so the host starts it on the lowest installed runtime whose major version is 10
        /// or higher. The analyzers and source generators of an SDK can reference the assemblies of the runtime of that SDK.
        /// For example, the source-built .NET 11 SDK of Ubuntu references <c>System.Collections.Immutable</c> 11.0.0.0.
        /// When a .NET 10 runtime is installed beside that SDK, the compiler runs on .NET 10, and every analyzer of the SDK
        /// fails to load with CS8032.
        /// </para>
        /// <para>
        /// MSBuild runs on the runtime of the SDK that drives the build, so this method returns the version of the
        /// runtime of the current process. It returns <see langword="null"/> when that runtime is older than the
        /// target framework of the compiler, or when it is not installed under the root of the dotnet host that starts
        /// the compiler. On .NET Framework, which is the case of the framework-to-core bridge task, it always returns
        /// <see langword="null"/>.
        /// </para>
        /// </remarks>
        internal static string? GetToolFrameworkVersion(string dotNetHostPath)
        {
#if NET
            // The compiler targets net10.0, and dotnet exec cannot start it on an older runtime.
            if (Environment.Version.Major < 10)
            {
                return null;
            }

            if (GetToolDotNetRoot(dotNetHostPath, logger: null) is not { } dotNetRoot)
            {
                return null;
            }

            var frameworkDirectory = Path.Combine(dotNetRoot, "shared", "Microsoft.NETCore.App");

            // The name of the directory of the current runtime includes any prerelease suffix, which Environment.Version
            // does not. The directory is unknown when the host is single-file or native AOT, so Environment.Version is
            // the fallback.
#pragma warning disable IL3000 // An empty Assembly.Location is handled by the fallback.
            var runtimeDirectory = Path.GetDirectoryName(typeof(object).Assembly.Location);
#pragma warning restore IL3000

            string?[] candidates = [Path.GetFileName(runtimeDirectory), Environment.Version.ToString(3)];

            foreach (var candidate in candidates)
            {
#pragma warning disable RS0030 // GetToolDotNetRoot returns a fully qualified path.
                if (!string.IsNullOrEmpty(candidate) && Directory.Exists(Path.Combine(frameworkDirectory, candidate)))
#pragma warning restore RS0030
                {
                    return candidate;
                }
            }
#endif

            return null;
        }
        // </Metalama>
    }
}
