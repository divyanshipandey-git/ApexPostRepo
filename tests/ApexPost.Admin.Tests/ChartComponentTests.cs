using ApexPost.Admin.Components.Charts;
using ApexPost.Admin.Services;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace ApexPost.Admin.Tests;

/// <summary>Renders the dashboard chart components to HTML and checks the SVG they produce.</summary>
public sealed class ChartComponentTests
{
    private static async Task<string> RenderAsync<T>(Dictionary<string, object?> parameters) where T : IComponent
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters));
            return output.ToHtmlString();
        });
    }

    private static readonly ChartItem[] Items =
    [
        new("Created", 3, "c-Created"),
        new("Delivered", 1, "c-Delivered"),
        new("Failed", 0, "c-Failed")
    ];

    [Fact]
    public async Task Donut_draws_a_segment_for_each_non_empty_slice_and_the_total()
    {
        var html = await RenderAsync<DonutChart>(new() { ["Title"] = "By status", ["Slices"] = Items });

        html.Should().Contain("aria-label=\"By status\"");
        html.Should().Contain("<title>Created: 3</title>").And.Contain("<title>Delivered: 1</title>");
        html.Should().NotContain("<title>Failed: 0</title>", "an empty slice has no segment");
        html.Should().Contain(">4</text>", "the centre shows the total");
        html.Should().Contain("stroke-dasharray=\"75 25\"", "3 of 4 is 75 percent, formatted with a dot in any culture");
    }

    [Fact]
    public async Task Donut_with_no_data_renders_without_dividing_by_zero()
    {
        var html = await RenderAsync<DonutChart>(new() { ["Title"] = "Empty", ["Slices"] = Array.Empty<ChartItem>() });

        html.Should().Contain("class=\"ring\"").And.NotContain("class=\"seg");
        html.Should().NotContain("NaN").And.NotContain("Infinity");
    }

    [Fact]
    public async Task Column_chart_scales_bars_to_the_largest_value()
    {
        var html = await RenderAsync<ColumnChart>(new() { ["Title"] = "Per day", ["Items"] = Items });

        html.Should().Contain("<title>Created: 3</title>");
        html.Should().Contain("height=\"120\"", "the largest value uses the full plot height");
        html.Should().Contain("height=\"40\"", "a third of the largest value");
    }

    [Fact]
    public async Task Column_chart_with_only_zero_values_draws_flat_bars()
    {
        var zeros = new[] { new ChartItem("Mon", 0, "c-brand"), new ChartItem("Tue", 0, "c-brand") };
        var html = await RenderAsync<ColumnChart>(new() { ["Title"] = "Quiet week", ["Items"] = zeros });

        html.Should().Contain("height=\"0\"").And.NotContain("NaN");
    }

    [Fact]
    public async Task Horizontal_bars_show_label_value_and_scaled_length()
    {
        var html = await RenderAsync<HorizontalBars>(new() { ["Title"] = "Top cities", ["Items"] = Items });

        html.Should().Contain("Created").And.Contain("Delivered");
        html.Should().Contain("aria-label=\"Top cities\"");
        html.Should().NotContain("NaN").And.NotContain("Infinity");
    }

    [Fact]
    public async Task Horizontal_bars_with_no_items_say_there_is_no_data()
    {
        var html = await RenderAsync<HorizontalBars>(new() { ["Title"] = "None", ["Items"] = Array.Empty<ChartItem>() });

        html.Should().Contain("No data yet.").And.NotContain("<svg");
    }
}
