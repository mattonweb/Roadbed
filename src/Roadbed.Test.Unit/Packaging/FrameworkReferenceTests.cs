namespace Roadbed.Test.Unit.Packaging;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Regression guards on the framework assemblies the shipped Roadbed libraries reference.
/// </summary>
/// <remarks>
/// <para>
/// Roadbed.Logging 1.2.2 shipped with a reference to
/// <c>System.Diagnostics.DiagnosticSource</c> 11.0.0.0, taken from a package built for
/// .NET 11. A net10.0 application supplies 10.0.0.0, and the runtime does not bind a
/// request for a higher version to a lower one, so the methods that touch it fail with
/// <see cref="FileNotFoundException"/> while the application still starts.
/// </para>
/// <para>
/// The references are read from metadata without loading the assemblies, because a test
/// host may resolve the higher version from its own output folder and hide the defect.
/// </para>
/// </remarks>
[TestClass]
public sealed class FrameworkReferenceTests
{
    #region Private Fields

    /// <summary>
    /// Highest major version a framework reference may carry on the .NET release the libraries target.
    /// </summary>
    private const int HighestFrameworkMajorVersion = 10;

    /// <summary>
    /// The libraries that ship as the Roadbed set. Written out rather than discovered, so a library that stops being
    /// built or copied fails the tests instead of leaving them.
    /// </summary>
    private static readonly string[] LibraryNames =
    [
        "Roadbed.Common",
        "Roadbed.Crud",
        "Roadbed.Data",
        "Roadbed.Data.Dapper",
        "Roadbed.Data.MySql",
        "Roadbed.Data.Postgresql",
        "Roadbed.Data.Sqlite",
        "Roadbed.DbQueue",
        "Roadbed.DbQueue.MySql",
        "Roadbed.IO",
        "Roadbed.IO.Csv",
        "Roadbed.IO.Xlsx",
        "Roadbed.Logging",
        "Roadbed.Logging.MySql",
        "Roadbed.Logging.Sqlite",
        "Roadbed.Messaging",
        "Roadbed.Net",
        "Roadbed.Scheduling",
        "Roadbed.Secrets.KeePass",
        "Roadbed.Security.Pin",
    ];

    #endregion Private Fields

    #region Public Methods

    /// <summary>
    /// Verifies that the libraries this class checks are exactly the ones that were built, so that a new library
    /// cannot ship unchecked and a missing one cannot go unnoticed.
    /// </summary>
    [TestMethod]
    public void OutputFolder_RoadbedLibraries_MatchTheListedSet()
    {
        // Arrange (Given)
        string[] expectedNames = LibraryNames;

        // Act (When)
        List<string> actualNames = Directory
            .EnumerateFiles(AppContext.BaseDirectory, "Roadbed.*.dll")
            .Select(path => Path.GetFileNameWithoutExtension(path))
            .Where(name => !name.StartsWith("Roadbed.Test.", StringComparison.Ordinal))
            .ToList();

        // Assert (Then)
        CollectionAssert.AreEquivalent(
            expectedNames,
            actualNames,
            "The Roadbed libraries in the output folder must be exactly the listed ones. Add a new library to the list on purpose.");
    }

    /// <summary>
    /// Verifies that a net10.0 application can load every framework assembly the libraries ask for, because the
    /// shared framework cannot satisfy a reference to a later major version.
    /// </summary>
    [TestMethod]
    public void AssemblyReferences_FrameworkAssemblies_DoNotExceedTargetFrameworkMajorVersion()
    {
        // Arrange (Given)
        string[] libraryNames = LibraryNames;

        // Act (When)
        List<string> offenders = libraryNames
            .SelectMany(libraryName => ReadFrameworkReferencesAboveTarget(libraryName))
            .ToList();

        // Assert (Then)
        string offenderLines = string.Join(Environment.NewLine, offenders);
        Assert.IsEmpty(
            offenders,
            "A net10.0 application cannot load these framework references:" + Environment.NewLine + offenderLines);
    }

    #endregion Public Methods

    #region Private Methods

    /// <summary>
    /// Reads one library's metadata and describes each framework reference above the target major version.
    /// </summary>
    /// <param name="libraryName">Assembly name of the library, without the file extension.</param>
    /// <returns>One line per offending reference, as <c>library -> reference version</c>.</returns>
    private static List<string> ReadFrameworkReferencesAboveTarget(string libraryName)
    {
        string libraryPath = Path.Combine(AppContext.BaseDirectory, libraryName + ".dll");

        using (FileStream stream = File.OpenRead(libraryPath))
        {
            using (PEReader peReader = new PEReader(stream))
            {
                MetadataReader metadataReader = peReader.GetMetadataReader();

                return metadataReader.AssemblyReferences
                    .Select(handle => metadataReader.GetAssemblyReference(handle))
                    .Where(reference => reference.Version.Major > HighestFrameworkMajorVersion)
                    .Where(reference => IsFrameworkName(metadataReader.GetString(reference.Name)))
                    .Select(reference => $"{libraryName} -> {metadataReader.GetString(reference.Name)} {reference.Version}")
                    .ToList();
            }
        }
    }

    /// <summary>
    /// Tells whether an assembly name belongs to the namespaces the framework and its extensions ship under.
    /// </summary>
    /// <param name="assemblyName">Assembly name to check.</param>
    /// <returns><see langword="true"/> when the name starts with <c>System.</c> or <c>Microsoft.</c>.</returns>
    private static bool IsFrameworkName(string assemblyName)
    {
        return assemblyName.StartsWith("System.", StringComparison.Ordinal)
            || assemblyName.StartsWith("Microsoft.", StringComparison.Ordinal);
    }

    #endregion Private Methods
}
