// Spec: docs/spec/refactoring.md
#include <doctest.h>

#include "CaptureRules.h"

using namespace windv;

TEST_CASE("The recording time tracker reports changes and jumps")
{
	RecordingTimeTracker tracker;
	CHECK_FALSE(tracker.Update(0).changed);

	auto first = tracker.Update(1000);
	CHECK(first.changed);
	CHECK(first.jump == 0);
	CHECK(tracker.Current() == 1000);
	CHECK_FALSE(tracker.Update(1000).changed);

	CHECK(tracker.Update(1001).jump == 1);
	CHECK(tracker.Update(900).jump == 101);
}

TEST_CASE("A frame without a timestamp doesn't move the point jumps are measured from")
{
	RecordingTimeTracker tracker;
	tracker.Update(1000);

	auto missing = tracker.Update(0);
	CHECK(missing.changed);
	CHECK(missing.jump == 0);
	CHECK(tracker.Current() == 0);

	CHECK(tracker.Update(1005).jump == 5);
}

TEST_CASE("A new file starts when the file is full or a new scene begins")
{
	CHECK_FALSE(ShouldStartNewFile(99, 100, 0, 1));
	CHECK(ShouldStartNewFile(100, 100, 0, 1));
	CHECK_FALSE(ShouldStartNewFile(10, 100, 1, 1));
	CHECK(ShouldStartNewFile(10, 100, 2, 1));
	CHECK_FALSE(ShouldStartNewFile(10, 100, 3600, 0));
}

TEST_CASE("Every Nth frame is kept, starting with the first")
{
	CHECK(ShouldKeepFrame(0, 3));
	CHECK_FALSE(ShouldKeepFrame(1, 3));
	CHECK_FALSE(ShouldKeepFrame(2, 3));
	CHECK(ShouldKeepFrame(3, 3));
	CHECK(ShouldKeepFrame(1, 1));
	CHECK(ShouldKeepFrame(1, 0));
}

TEST_CASE("A capture length of zero never ends the capture")
{
	CHECK_FALSE(ReachedCaptureLength(1'000'000, 0));
	CHECK_FALSE(ReachedCaptureLength(99, 100));
	CHECK(ReachedCaptureLength(100, 100));
}

// Spec: docs/spec/split-by-day.md
TEST_CASE("Only a change of recording date is another day")
{
	std::tm noon{};
	noon.tm_year = 105;
	noon.tm_mon = 7;
	noon.tm_mday = 14;
	noon.tm_hour = 12;
	noon.tm_isdst = -1;
	const std::time_t start = std::mktime(&noon);
	constexpr std::time_t kHour = 3600;
	CHECK_FALSE(windv::IsOtherRecordingDay(start, start + 11 * kHour));
	CHECK(windv::IsOtherRecordingDay(start, start + 13 * kHour)); // past midnight
	CHECK(windv::IsOtherRecordingDay(start, start - 24 * kHour)); // an older recording further on
	CHECK_FALSE(windv::IsOtherRecordingDay(start, 0));
	CHECK_FALSE(windv::IsOtherRecordingDay(0, start));
}
