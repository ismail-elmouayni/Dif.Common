namespace Dif.Common.TextResolution.Tests;

public class TermResolverTests
{
    private static readonly TermResolver _colors = new(
        [
            new("Black", ["noir", "noire", "nera", "schwarz", "black"]),
            new("Navy", ["bleu marine", "navy"]),
            new("Blue", ["bleu", "azul"]),
            new("Brown", ["marron", "marrone"]),
            new("Burgundy", ["bordeaux"]),
            new("Green", ["vert"]),
            new("Gold", ["doré", "gold"], ["médaillon", "hardware"]),
        ],
        new TermResolverOptions(["Marlon"]));

    [Theory]
    [InlineData("Borsa NERA in pelle", "Black")]
    [InlineData("Tasche, schwarz", "Black")]
    [InlineData("sac bleu-marine", "Navy")]
    [InlineData("sac bleu", "Blue")]
    [InlineData("sac dore", "Gold")]
    [InlineData("sac bordeuax", "Burgundy")]
    [InlineData("sac maron", null)]
    [InlineData("sac marronn", "Brown")]
    [InlineData("sac Marlon", null)]
    [InlineData("ouverture zippée", null)]
    [InlineData("médaillon GG doré", null)]
    [InlineData("gold tone hardware", null)]
    public void Find_reads_whole_words_in_any_language_and_tolerates_typos_in_long_words(string text, string? expected) =>
        Assert.Equal(expected, _colors.Find(text).FirstOrDefault()?.Label);

    [Fact]
    public void Find_keeps_the_reading_order_and_the_position_in_the_folded_text()
    {
        const string text = "Cœur bleu marine et bordeuax";

        var found = _colors.Find(text);

        Assert.Equal([new TermMatch("Navy", 6, 11, false), new TermMatch("Burgundy", 21, 8, true)], found);
        Assert.Equal("bleu marine", TextNormalizer.Fold(text).Substring(found[0].Index, found[0].Length));
    }

    [Fact]
    public void A_typo_equally_close_to_two_labels_is_not_resolved()
    {
        var resolver = new TermResolver([new("A", ["marbre"]), new("B", ["marche"])]);

        Assert.Empty(resolver.Find("marbhe"));
    }

    [Fact]
    public void A_term_shared_by_two_labels_is_refused() =>
        Assert.Throws<ArgumentException>(() => new TermResolver([new("A", ["rosa"]), new("B", ["Rosa"])]));

    [Theory]
    [InlineData("micheal", "michael", 1)]
    [InlineData("dyonisus", "dionysus", 2)]
    [InlineData("", "abc", 3)]
    [InlineData("britt", "britt", 0)]
    public void Distance_counts_a_swap_of_neighbours_as_one_error(string left, string right, int expected) =>
        Assert.Equal(expected, EditDistance.Between(left, right));
}
