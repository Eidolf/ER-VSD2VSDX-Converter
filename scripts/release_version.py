#!/usr/bin/env python3
import datetime
import os
import re
import subprocess


STABLE_TAG = re.compile(r"^v([0-9]{4})\.(1[0-2]|[1-9])\.([1-9][0-9]*)$")


def calculate_version(event, ref, run_number, now, tags):
    if event == "push" and ref.startswith("refs/tags/"):
        tag = ref[len("refs/tags/"):]
        if STABLE_TAG.fullmatch(tag):
            return tag[1:], "stable"
        return f"0.0.0+ci.{run_number}", "ci"

    if event == "push" and ref == "refs/heads/main":
        year, month = now.year, now.month
        patches = []
        for tag in tags:
            match = STABLE_TAG.fullmatch(tag)
            if match and int(match.group(1)) == year and int(match.group(2)) == month:
                patches.append(int(match.group(3)))

        candidate = max(patches, default=0) + 1
        timestamp = now.strftime("%Y%m%d.h%H%M")
        version = f"{year}.{month}.{candidate}-nightly.{timestamp}.t{run_number}"
        return version, "nightly"

    return f"0.0.0+ci.{run_number}", "ci"


def main():
    tags = subprocess.check_output(["git", "tag", "--list"], text=True).splitlines()
    now = datetime.datetime.now(datetime.timezone.utc)
    version, channel = calculate_version(
        os.environ["GITHUB_EVENT_NAME"],
        os.environ["GITHUB_REF"],
        os.environ["GITHUB_RUN_NUMBER"],
        now,
        tags,
    )
    print(f"value={version}")
    print(f"channel={channel}")


if __name__ == "__main__":
    main()
