namespace K4System.Tests.Domain;

using K4System.Services;

public class ClanTagTests
{
	// CS2 adds the outer brackets on the scoreboard, so K4 must not send its own: "[TOP #2 [Owner]]" was the bug.
	[Theory]
	[InlineData(new[] { "TOP #2", "[Owner]" }, "TOP #2 · Owner")]
	[InlineData(new[] { "[TOP #2]", "[Owner]" }, "TOP #2 · Owner")]
	[InlineData(new[] { "TR", "TOP #2 · Owner" }, "TR · TOP #2 · Owner")]
	[InlineData(new[] { "[SI]" }, "SI")]
	[InlineData(new[] { "Global Elite" }, "Global Elite")]
	[InlineData(new[] { " [ Admin ] " }, "Admin")]
	[InlineData(new[] { "[A] [B]" }, "[A] [B]")]
	[InlineData(new[] { "[]", "Owner" }, "Owner")]
	[InlineData(new[] { "", "" }, "")]
	public void Tags_drop_their_brackets_and_join_with_a_dot(string[] parts, string expected)
		=> Assert.Equal(expected, ClanTagService.Compose(parts));

	[Fact]
	public void Missing_parts_are_skipped()
		=> Assert.Equal("Owner", ClanTagService.Compose(null, "[Owner]"));

	[Fact]
	public void Top_tag_is_composed_with_the_admin_tag()
		=> Assert.Equal("TOP #2 #5 · Owner", ClanTagService.Compose("TOP #2 #5", "[Owner]"));

	[Theory]
	[InlineData(null, "TOP #{placement} {userid}", true, 5, "[Founder]", "#5 · Founder")]
	[InlineData(null, "[{userid}] TOP{placement}", true, 5, "[Founder]", "[#5] · Founder")]
	[InlineData("TOP #2 #5", "TOP #{placement} {userid}", true, 5, "[Founder]", "TOP #2 #5 · Founder")]
	[InlineData("TOP #2", "TOP #{placement}", true, 5, "[Founder]", "TOP #2 · #5 · Founder")]
	[InlineData(null, "TOP #{placement} {userid}", false, 5, "[Founder]", "Founder")]
	[InlineData(null, "TOP #{placement} {userid}", true, null, "[Founder]", "Founder")]
	public void User_id_is_included_even_without_a_top_placement(string? top, string format, bool showUserId, int? userId, string tag, string expected)
		=> Assert.Equal(expected, ClanTagService.ComposeWithUserId(top, format, showUserId, userId, tag));

	[Theory]
	[InlineData("[{userid}] TOP{placement}", true, 5, "[#5]")]
	[InlineData("TOP #{placement} [{userid}]", true, 5, "[#5]")]
	[InlineData("{userid} TOP #{placement}", true, 5, "#5")]
	[InlineData("[{userid}] TOP{placement}", false, 5, null)]
	public void User_id_only_format_keeps_its_custom_wrapper(string format, bool showUserId, int? userId, string? expected)
		=> Assert.Equal(expected, ClanTagService.FormatUserIdOnly(format, showUserId, userId));

	[Theory]
	[InlineData("TOP #{placement} {userid}", 2, true, 5, "TOP #2 #5")]
	[InlineData("{userid} TOP #{placement}", 2, true, 5, "#5 TOP #2")]
	[InlineData("#{userid} TOP {placement}", 2, true, 5, "#5 TOP 2")]
	[InlineData("{userid} TOP #{placement}", 2, false, 5, " TOP #2")]
	[InlineData("{userid} TOP #{placement}", 2, true, null, " TOP #2")]
	public void Top_placement_format_can_put_user_id_at_the_requested_position(string format, int placement, bool showUserId, int? userId, string expected)
		=> Assert.Equal(expected, ClanTagService.FormatTopPlacement(format, placement, showUserId, userId));
}
