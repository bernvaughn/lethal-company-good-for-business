using GoodForBusiness.Logic;
using GoodForBusiness.Logic.SoftMods;
using Xunit;

namespace GoodForBusiness.Tests.SoftMods;

public class LiveRecipesTests
{
    private readonly List<RecipeDef> _station = new();
    private readonly FakeEnvironment _env = new();
    private readonly LiveRecipes _reader;
    private int _reads;
    private static readonly RecipeDef Soup = new(new[] { new[] { 3, 3 } }, 3, 4, false, 1, 1, 0, 1f);

    public LiveRecipesTests()
    {
        _reader = new LiveRecipes(() =>
        {
            _reads++;
            return _station;
        }, raw => raw.Cast<RecipeDef>().ToArray(), _env.Log);
    }

    [Fact]
    public void Filled_list_is_cached_until_the_next_lobby()
    {
        _station.Add(Soup);
        Assert.Same(Soup, Assert.Single(_reader.Get()!));
        _station.Clear();
        _reader.NewLanding();
        Assert.Single(_reader.Get()!);
        Assert.Equal(1, _reads);
        Assert.Empty(_env.Lines);
        _reader.Reset();
        Assert.Empty(_reader.Get()!);
        Assert.False(_reader.UseFallback);
    }

    [Fact]
    public void Late_recipes_restore_foraging_and_cooking_once()
    {
        Assert.Empty(_reader.Get()!);
        Assert.False(_reader.UseFallback);
        Assert.Contains("count 0", Assert.Single(_env.Lines).Text);
        _station.Add(Soup);
        Assert.Empty(_reader.Get()!);
        Assert.Equal(1, _reads);

        _reader.NewLanding();
        var recipes = _reader.Get()!;
        var pool = CookingRules.ForagePool(new[] { new ForageCandidate("Carrot", new[] { 3 }, true, -1, false) }, recipes);
        Assert.Equal("Carrot", Assert.Single(pool).Name);
        Assert.Equal(0, CookingRules.Match(recipes, new[] { new[] { 3 }, new[] { 3 }, new[] { 3 } }));
        _reader.NewLanding();
        Assert.Single(_reader.Get()!);
        Assert.Equal(2, _reads);
        Assert.Equal(1, _env.Warnings);
        Assert.Equal(1, _env.Infos);
        Assert.False(_reader.UseFallback);
    }

    [Fact]
    public void Empty_list_warns_once_across_landings_and_lobbies()
    {
        Assert.Empty(_reader.Get()!);
        _reader.NewLanding();
        Assert.Empty(_reader.Get()!);
        _reader.Reset();
        Assert.Empty(_reader.Get()!);
        Assert.Equal(3, _reads);
        Assert.Equal(1, _env.Warnings);
        Assert.False(_reader.UseFallback);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Only_unreadable_data_enables_the_random_dish(bool missing)
    {
        var reader = new LiveRecipes(() => missing ? null : throw new MissingFieldException("Plugin.crockpot"),
            _ => throw new InvalidOperationException(), _env.Log);
        Assert.Null(reader.Get());
        Assert.True(reader.UseFallback);
        reader.NewLanding();
        Assert.Null(reader.Get());
        Assert.Equal(1, _env.Warnings);
        Assert.Contains(missing ? "null" : "Plugin.crockpot", _env.Lines[0].Text);
    }
}
