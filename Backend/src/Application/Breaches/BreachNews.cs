namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <param name="Stories">The stories active now on the breached network, latest start first.</param>
/// <param name="NextChangeInSeconds">Whole seconds until a story starts or ends, at most an hour;
/// <see langword="null"/> when none will.</param>
public sealed record BreachNews(IReadOnlyList<BreachStory> Stories, int? NextChangeInSeconds);
