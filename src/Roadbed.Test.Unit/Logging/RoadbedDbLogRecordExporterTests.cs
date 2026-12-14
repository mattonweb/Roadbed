namespace Roadbed.Test.Unit.Logging;

using System;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Roadbed.Logging;

/// <summary>
/// Unit tests for the parts of <see cref="RoadbedDbLogRecordExporter"/>
/// that can be exercised without constructing an OpenTelemetry
/// <c>LogRecord</c> (which has no public constructor in v1.15.x).
/// </summary>
/// <remarks>
/// End-to-end mapping coverage that exercises a real <c>LogRecord</c> lives
/// in <c>Roadbed.Test.Integration</c>; here we cover the deterministic
/// predicates that the exporter uses to decide whether to enqueue a record.
/// </remarks>
[TestClass]
public class RoadbedDbLogRecordExporterTests
{
    #region Public Methods

    /// <summary>
    /// Verifies that categories under any configured recursion-guard prefix are dropped.
    /// </summary>
    [TestMethod]
    public void IsRecursionGuarded_CategoryMatchesGuardPrefix_ReturnsTrue()
    {
        // Arrange (Given)
        var options = new LoggingOptions();
        var channel = new LoggingChannel(options);
        var exporter = new RoadbedDbLogRecordExporter(
            channelAccessor: () => channel,
            options: options);

        // Act (When) + Assert (Then)
        Assert.IsTrue(exporter.IsRecursionGuarded("Roadbed.Logging.Hosted.LogWriterHostedService"));
        Assert.IsTrue(exporter.IsRecursionGuarded("Roadbed.Data.MySql.MySqlExecutor"));
        Assert.IsTrue(exporter.IsRecursionGuarded("MySqlConnector.MySqlBulkCopy"));
    }

    /// <summary>
    /// Verifies that categories outside every guard prefix flow through.
    /// </summary>
    [TestMethod]
    public void IsRecursionGuarded_UnrelatedCategory_ReturnsFalse()
    {
        // Arrange (Given)
        var options = new LoggingOptions();
        var channel = new LoggingChannel(options);
        var exporter = new RoadbedDbLogRecordExporter(
            channelAccessor: () => channel,
            options: options);

        // Act (When) + Assert (Then)
        Assert.IsFalse(exporter.IsRecursionGuarded("Pebble.Bronze.PlacesLoader"));
        Assert.IsFalse(exporter.IsRecursionGuarded("Microsoft.AspNetCore.Hosting"));
    }

    /// <summary>
    /// Verifies that null or empty categories do not trip the guard.
    /// </summary>
    [TestMethod]
    public void IsRecursionGuarded_NullOrEmptyCategory_ReturnsFalse()
    {
        // Arrange (Given)
        var options = new LoggingOptions();
        var channel = new LoggingChannel(options);
        var exporter = new RoadbedDbLogRecordExporter(
            channelAccessor: () => channel,
            options: options);

        // Act (When) + Assert (Then)
        Assert.IsFalse(exporter.IsRecursionGuarded(null));
        Assert.IsFalse(exporter.IsRecursionGuarded(string.Empty));
    }

    /// <summary>
    /// Verifies that a custom guard prefix the host appended is honored.
    /// </summary>
    [TestMethod]
    public void IsRecursionGuarded_HostAddedGuardPrefix_IsHonored()
    {
        // Arrange (Given)
        var options = new LoggingOptions();
        options.RecursionGuardCategories.Add("Pebble.Noisy");
        var channel = new LoggingChannel(options);
        var exporter = new RoadbedDbLogRecordExporter(
            channelAccessor: () => channel,
            options: options);

        // Act (When) + Assert (Then)
        Assert.IsTrue(exporter.IsRecursionGuarded("Pebble.Noisy.Subsystem"));
        Assert.IsFalse(exporter.IsRecursionGuarded("Pebble.Quiet.Subsystem"));
    }

    /// <summary>
    /// Verifies that constructing the exporter does NOT invoke the channel
    /// accessor. The OTel processor factory must be able to instantiate the
    /// exporter before <c>LoggingModule.Register</c> has registered
    /// <see cref="LoggingChannel"/>; lazy resolution defends against that
    /// build-order race.
    /// </summary>
    [TestMethod]
    public void Constructor_DoesNotEagerlyInvokeChannelAccessor()
    {
        // Arrange (Given)
        var options = new LoggingOptions();
        int accessorInvocations = 0;
        Func<LoggingChannel> accessor = () =>
        {
            accessorInvocations++;
            return new LoggingChannel(options);
        };

        // Act (When)
        _ = new RoadbedDbLogRecordExporter(accessor, options);

        // Assert (Then)
        Assert.AreEqual(
            0,
            accessorInvocations,
            "Constructor must defer channel resolution until first Export.");
    }

    /// <summary>
    /// Verifies that a null exception formats to null.
    /// </summary>
    [TestMethod]
    public void FormatException_Null_ReturnsNull()
    {
        // Act (When) + Assert (Then)
        Assert.IsNull(RoadbedDbLogRecordExporter.FormatException(null));
    }

    /// <summary>
    /// Verifies that the full text carries the type name and a stack frame.
    /// </summary>
    [TestMethod]
    public void FormatException_ThrownException_ContainsTypeMessageAndStackFrame()
    {
        // Arrange (Given)
        Exception thrown = Throw(new InvalidOperationException("boom"));

        // Act (When)
        string? result = RoadbedDbLogRecordExporter.FormatException(thrown);

        // Assert (Then)
        Assert.IsNotNull(result);
        Assert.StartsWith(typeof(InvalidOperationException).FullName!, result);
        Assert.Contains("boom", result);
        Assert.Contains("   at ", result);
    }

    /// <summary>
    /// Verifies that inner exceptions are included.
    /// </summary>
    [TestMethod]
    public void FormatException_InnerException_ContainsInnerText()
    {
        // Arrange (Given)
        Exception inner = Throw(new ArgumentException("inner-detail"));
        Exception outer = Throw(new InvalidOperationException("outer", inner));

        // Act (When)
        string? result = RoadbedDbLogRecordExporter.FormatException(outer);

        // Assert (Then)
        Assert.IsNotNull(result);
        Assert.Contains("inner-detail", result);
        Assert.Contains(" ---> ", result);
    }

    /// <summary>
    /// Verifies that oversized text is capped and ends with the marker.
    /// </summary>
    [TestMethod]
    public void FormatException_Oversized_IsCappedWithMarker()
    {
        // Arrange (Given)
        Exception thrown = Throw(new InvalidOperationException(new string('x', 40000)));
        int fullLength = thrown.ToString().Length;

        // Act (When)
        string? result = RoadbedDbLogRecordExporter.FormatException(thrown);

        // Assert (Then)
        Assert.IsNotNull(result);
        Assert.IsLessThanOrEqualTo(RoadbedDbLogRecordExporter.MaxExceptionChars, result.Length);
        Assert.EndsWith($"of {fullLength} characters]", result);
        Assert.Contains("[truncated by Roadbed.Logging: kept ", result);
    }

    /// <summary>
    /// Verifies that capped four-byte text fits a MySQL TEXT column.
    /// </summary>
    [TestMethod]
    public void FormatException_OversizedUtf8_FitsMySqlText()
    {
        // Arrange (Given)
        Exception thrown = Throw(new InvalidOperationException(string.Concat(System.Linq.Enumerable.Repeat("\U0001F600", 40000))));

        // Act (When)
        string? result = RoadbedDbLogRecordExporter.FormatException(thrown);

        // Assert (Then)
        Assert.IsNotNull(result);
        Assert.IsLessThanOrEqualTo(65535, Encoding.UTF8.GetByteCount(result));
    }

    #endregion Public Methods

    #region Private Methods

    private static Exception Throw(Exception exception)
    {
        try
        {
            throw exception;
        }
        catch (Exception caught)
        {
            return caught;
        }
    }

    #endregion Private Methods
}
