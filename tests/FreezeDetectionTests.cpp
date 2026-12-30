// Spec: docs/spec/tape-end-freeze.md
#include <doctest.h>

#include "DVTimecode.h"
#include "FreezeDetection.h"

#include <vector>

using namespace windv;

namespace {

using Frame = std::vector<std::uint8_t>;

constexpr std::size_t kTimecodeOffset = 80 + 3 + 3; // first pack of the first subcode block
constexpr std::size_t kVideoBlock = 7 * 80;         // the first video block
constexpr std::size_t kAudioBlock = 6 * 80;         // the first audio block

// A frame with a tape timecode of 00:00:00:<frames> (BCD) and a plain picture.
Frame MakeFrame(std::uint8_t frames, std::uint8_t picture = 0x11)
{
	Frame frame(kDVFrameSizeNTSC, 0xff);
	frame[kTimecodeOffset] = 0x13;
	frame[kTimecodeOffset + 1] = frames;
	frame[kTimecodeOffset + 2] = 0;
	frame[kTimecodeOffset + 3] = 0;
	frame[kTimecodeOffset + 4] = 0;
	frame[kVideoBlock + 10] = picture;
	return frame;
}

Frame WithoutTimecode(Frame frame)
{
	frame[kTimecodeOffset] = 0xff;
	return frame;
}

} // namespace

TEST_CASE("The tape timecode is read from the subcode")
{
	CHECK(GetDVTapeTimecode(MakeFrame(0x01)).has_value());
	CHECK(GetDVTapeTimecode(MakeFrame(0x01)) != GetDVTapeTimecode(MakeFrame(0x02)));
	CHECK_FALSE(GetDVTapeTimecode(WithoutTimecode(MakeFrame(0x01))).has_value());
	CHECK_FALSE(GetDVTapeTimecode(MakeFrame(0x0f)).has_value()); // not a BCD digit
	CHECK_FALSE(GetDVTapeTimecode(Frame(100, 0)).has_value());
}

TEST_CASE("Only the video data makes a picture different")
{
	const Frame frame = MakeFrame(1);
	CHECK(SameDVPicture(frame, frame));
	CHECK_FALSE(SameDVPicture(frame, MakeFrame(1, 0x22)));

	Frame other = frame;
	other[kAudioBlock + 10] = 0;   // audio
	other[kVideoBlock + 3] = 0x0f; // only the error status differs
	CHECK(SameDVPicture(frame, other));

	other[kVideoBlock + 3] = 0xf0; // the quantiser number differs
	CHECK_FALSE(SameDVPicture(frame, other));

	CHECK_FALSE(SameDVPicture(Frame{}, frame));
}

TEST_CASE("A frame is frozen when neither the timecode nor the picture moves")
{
	FrozenFrameDetector detector;
	CHECK_FALSE(detector.Next(MakeFrame(1))); // nothing to compare with
	CHECK(detector.Next(MakeFrame(1)));
	CHECK_FALSE(detector.Next(MakeFrame(2)));       // a still subject: the tape runs on
	CHECK_FALSE(detector.Next(MakeFrame(2, 0x22))); // a repeated timecode: the picture moved
	CHECK_FALSE(detector.Next(WithoutTimecode(MakeFrame(2, 0x33))));
	CHECK(detector.Next(WithoutTimecode(MakeFrame(2, 0x33))));
}

TEST_CASE("A long freeze stops the capture, a short one is only left out")
{
	using Action = FreezeCut::Action;
	FreezeCut cut;
	CHECK(cut.Next(false, 10, 30) == Action::Write);
	CHECK(cut.Next(true, 10, 30) == Action::Skip);
	CHECK(cut.Next(true, 10, 30) == Action::Skip);
	CHECK(cut.Next(false, 10, 30) == Action::Write); // moving again: start counting afresh
	CHECK(cut.Next(true, 10, 30) == Action::Skip);
	CHECK(cut.Next(true, 10, 30) == Action::Skip);
	CHECK(cut.Next(true, 10, 30) == Action::Stop);
}

TEST_CASE("A capture is not stopped before the picture has moved")
{
	using Action = FreezeCut::Action;
	FreezeCut cut;
	for (int i = 0; i < 10; ++i) {
		CHECK(cut.Next(true, 10, 30) == Action::Skip);
	}
	CHECK(cut.Next(false, 10, 30) == Action::Write);

	cut.Reset();
	CHECK(cut.Next(true, 100, 30) == Action::Skip);
}

TEST_CASE("Everything is written when the limit is off")
{
	FreezeCut cut;
	CHECK(cut.Next(false, 10, 0) == FreezeCut::Action::Write);
	CHECK(cut.Next(true, 1000, 0) == FreezeCut::Action::Write);
}

TEST_CASE("The freeze that ends a capture depends on the settings")
{
	CHECK(FreezeLimit(0, false) == 0);
	CHECK(FreezeLimit(5, false) == 5 * kTicksPerSecond);
	CHECK(FreezeLimit(0, true) == kBlankTapeEnd);
	CHECK(FreezeLimit(5, true) == kBlankTapeEnd);
}

TEST_CASE("Skipping blank parts carries on past a short limit and stops after five minutes")
{
	using Action = FreezeCut::Action;
	const std::int64_t limit = FreezeLimit(5, true);
	FreezeCut cut;
	CHECK(cut.Next(false, kTicksPerSecond, limit) == Action::Write);
	for (int second = 1; second < 300; ++second) {
		REQUIRE(cut.Next(true, kTicksPerSecond, limit) == Action::Skip);
	}
	CHECK(cut.Held() == 299 * kTicksPerSecond);
	CHECK(cut.Next(true, kTicksPerSecond, limit) == Action::Stop);
	CHECK(cut.Next(false, kTicksPerSecond, limit) == Action::Write);
	CHECK(cut.Held() == 0);
}

TEST_CASE("Frames left out before the picture first moves are counted as skipped")
{
	FreezeCut cut;
	CHECK(cut.Next(true, 20, 30) == FreezeCut::Action::Skip);
	CHECK(cut.Next(true, 20, 30) == FreezeCut::Action::Skip);
	CHECK(cut.Held() == 40);
}
