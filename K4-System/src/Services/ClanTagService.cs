namespace K4System.Services;

using System.Globalization;
using CounterStrikeSharp.API.Core;
using K4System.Config;
using K4System.Players;

/// <summary>
/// Builds the scoreboard clan tag from the country, top placement, admin, and rank tags.
/// K4 only clears a tag it applied itself, so other plugins' tags are left alone.
/// </summary>
internal sealed class ClanTagService(PluginConfig config, CountryLookup countries, GameThread gameThread)
{
	public void Apply(K4Player player)
	{
		TagSettings settings = config.Tags;
		RankState? rank = player.Rank;
		string? tag = null;
		string? top = null;
		bool showTop = settings.TopPlacement.Enabled && rank is not null && rank.TopPlacement != 0 && rank.TopPlacement <= settings.TopPlacement.Max;
		bool hasTagSource = settings.ShowUserId && player.Controller.UserId.HasValue;

		if (settings.RankTags && rank is not null)
		{
			tag = rank.Rank.Tag ?? rank.Rank.Name;
			hasTagSource = true;
		}

		if (rank?.HideAdminTag == false)
		{
			foreach (AdminTag admin in settings.Admins)
			{
				if (admin.Tag is null || !Permissions.Has(player, admin.Permission))
					continue;

				tag = admin.Tag;
				hasTagSource = true;
				break;
			}
		}

		if (showTop && rank is not null)
		{
			top = FormatTopPlacement(settings.TopPlacement.Format, rank.TopPlacement, settings.ShowUserId, player.Controller.UserId);
			hasTagSource = true;
		}

		string combined = ComposeWithUserId(top, settings.TopPlacement.Format, settings.ShowUserId, player.Controller.UserId, tag);
		int version = ++player.ClanTagVersion;

		if (!settings.Country)
		{
			if (hasTagSource)
				SetTag(player, combined, version);
			else
				Release(player);
			return;
		}

		string? ip = player.Controller.IpAddress;
		countries.GetCountryCodeAsync(ip).ContinueWith(lookup =>
		{
			string country = lookup.IsCompletedSuccessfully ? lookup.Result : CountryLookup.Unknown;
			string complete = Compose(country, combined);
			gameThread.PostWorldUpdate(() => SetTag(player, complete, version));
		}, TaskScheduler.Default);
	}

	/// <summary>
	/// CS2 draws its own brackets around a clan tag, so "[Owner]" from a config would show as "[[Owner]]".
	/// Each part loses one pair of outer brackets, and the parts are joined with a dot: [TOP #2 · Owner].
	/// </summary>
	internal static string Compose(params string?[] parts)
		=> string.Join(" · ", parts.Select(Unwrap).Where(part => part.Length > 0));

	internal static string ComposeWithUserId(string? top, string topFormat, bool showUserId, int? userId, string? tag)
	{
		string? userIdTag = top is null
			? FormatUserIdOnly(topFormat, showUserId, userId)
			: UserIdTag(showUserId, userId);
		bool includedInTop = top is not null && userIdTag is not null && topFormat.Contains("{userid}", StringComparison.Ordinal);
		if (top is null && userIdTag is not null)
			return ComposeUserIdFallback(userIdTag, tag);

		return Compose(top, includedInTop ? null : userIdTag, tag);
	}

	private static string ComposeUserIdFallback(string userIdTag, string? tag)
	{
		string unwrappedTag = Unwrap(tag);
		return unwrappedTag.Length == 0 ? userIdTag : $"{userIdTag} · {unwrappedTag}";
	}

	internal static string? UserIdTag(bool enabled, int? userId)
		=> enabled && userId is int id ? $"#{id.ToString(CultureInfo.InvariantCulture)}" : null;

	internal static string? FormatUserIdOnly(string format, bool showUserId, int? userId)
	{
		string? replacement = UserIdTag(showUserId, userId);
		if (replacement is null)
			return null;

		const string userIdPlaceholder = "{userid}";
		const string placementPlaceholder = "{placement}";
		int userIdIndex = format.IndexOf(userIdPlaceholder, StringComparison.Ordinal);
		if (userIdIndex < 0)
			return replacement;

		int placementIndex = format.IndexOf(placementPlaceholder, StringComparison.Ordinal);
		string userIdFormat;
		if (placementIndex < 0)
			userIdFormat = format;
		else if (userIdIndex < placementIndex)
		{
			int end = userIdIndex + userIdPlaceholder.Length;
			while (end < format.Length && format[end] is ']' or ')')
				end++;
			userIdFormat = format[..end];
		}
		else
			userIdFormat = format[(placementIndex + placementPlaceholder.Length)..].Trim();

		return userIdFormat
			.Replace("#{userid}", replacement, StringComparison.Ordinal)
			.Replace(userIdPlaceholder, replacement, StringComparison.Ordinal);
	}

	internal static string FormatTopPlacement(string format, int placement, bool showUserId, int? userId)
	{
		string replacement = UserIdTag(showUserId, userId) ?? string.Empty;
		return format
			.Replace("#{userid}", replacement, StringComparison.Ordinal)
			.Replace("{userid}", replacement, StringComparison.Ordinal)
			.Replace("{placement}", placement.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
	}

	private static string Unwrap(string? part)
	{
		string text = part?.Trim() ?? string.Empty;
		// Only a single wrapping pair: "[A] [B]" stays as it is.
		bool wrapped = text.Length >= 2 && text[0] == '[' && text.IndexOf(']') == text.Length - 1 && text.LastIndexOf('[') == 0;
		return wrapped ? text[1..^1].Trim() : text;
	}

	public void Release(K4Player player)
	{
		++player.ClanTagVersion;

		if (!player.HasController || player.AppliedClanTag is null)
			return;

		if (player.ClanTag == player.AppliedClanTag)
			player.ClanTag = string.Empty;

		player.AppliedClanTag = null;
	}

	private static void SetTag(K4Player player, string tag, int version)
	{
		if (player.ClanTagVersion != version || !player.HasController || player.Controller.Connected != PlayerConnectedState.Connected || !player.IsHuman)
			return;

		if (player.ClanTag != tag)
			player.ClanTag = tag;

		player.AppliedClanTag = tag;
	}
}
