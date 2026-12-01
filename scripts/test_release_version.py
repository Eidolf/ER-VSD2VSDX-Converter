import datetime
import unittest

from release_version import calculate_version


class ReleaseVersionTests(unittest.TestCase):
    def setUp(self):
        self.now = datetime.datetime(2026, 11, 27, 18, 53, tzinfo=datetime.timezone.utc)

    def test_stable_tag_is_the_published_version(self):
        self.assertEqual(
            calculate_version("push", "refs/tags/v2026.11.4", "12", self.now, []),
            ("2026.11.4", "stable"),
        )

    def test_main_uses_next_patch_from_stable_tags_only(self):
        tags = [
            "v2026.11.3",
            "v2026.11.5",
            "v2026.11.4-nightly.20261125.1000.t45",
            "v2026.10.8",
            "v2026.11.01",
        ]
        self.assertEqual(
            calculate_version("push", "refs/heads/main", "7", self.now, tags),
            ("2026.11.6-nightly.20261127.h1853.t7", "nightly"),
        )

    def test_main_starts_at_patch_one_without_a_stable_tag_this_month(self):
        tags = ["v2026.10.8", "v2026.11.2-nightly.20261120.1000.t3"]
        self.assertEqual(
            calculate_version("push", "refs/heads/main", "8", self.now, tags),
            ("2026.11.1-nightly.20261127.h1853.t8", "nightly"),
        )

    def test_nightly_time_with_leading_zero_is_a_valid_prerelease_identifier(self):
        for hour, minute, expected in [(0, 0, "h0000"), (2, 16, "h0216"), (9, 59, "h0959")]:
            with self.subTest(hour=hour, minute=minute):
                now = self.now.replace(hour=hour, minute=minute)
                self.assertEqual(
                    calculate_version("push", "refs/heads/main", "4", now, []),
                    (f"2026.11.1-nightly.20261127.{expected}.t4", "nightly"),
                )

    def test_invalid_or_non_release_refs_are_ci_versions(self):
        self.assertEqual(
            calculate_version("push", "refs/tags/v2026.11.0", "9", self.now, []),
            ("0.0.0+ci.9", "ci"),
        )
        self.assertEqual(
            calculate_version("push", "refs/heads/feature", "10", self.now, []),
            ("0.0.0+ci.10", "ci"),
        )


if __name__ == "__main__":
    unittest.main()
