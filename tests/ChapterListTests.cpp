// Spec: docs/spec/chapters.md
#include "ChapterList.h"
#include "TimeFormat.h"

#include <doctest.h>

#include <string>

using windv::ChapterList;

namespace {

constexpr std::int64_t kSecond = 10'000'000;
constexpr std::time_t kStart = 1'124'000'000; // some day in 2005

std::string Title(std::time_t time)
{
	std::string title;
	for (const wchar_t c : windv::FormatTime(L"%Y-%m-%d %H:%M:%S", time)) {
		title += static_cast<char>(c);
	}
	return title;
}

std::string Chapter(const std::string& start, const std::string& end, const std::string& title)
{
	return "[CHAPTER]\nTIMEBASE=1/1000\nSTART=" + start + "\nEND=" + end + "\ntitle=" + title + "\n";
}

// One frame, a second long, with the given recording time.
void Frame(ChapterList& list, std::time_t recorded, int threshold = 1)
{
	list.Observe(recorded, threshold);
	list.Written(kSecond);
}

} // namespace

TEST_CASE("chapters: nothing written, nothing listed")
{
	const ChapterList list;
	CHECK(list.Empty());
	CHECK(list.Metadata() == ";FFMETADATA1\n");
}

TEST_CASE("chapters: a new one wherever the recording time jumps")
{
	ChapterList list;
	Frame(list, kStart);
	Frame(list, kStart + 1);
	Frame(list, kStart + 100); // the camcorder was stopped in between
	Frame(list, kStart + 101);
	Frame(list, kStart + 50); // an earlier recording further down the tape
	CHECK(list.Metadata() == ";FFMETADATA1\n" + Chapter("0", "2000", Title(kStart)) +
	                             Chapter("2000", "4000", Title(kStart + 100)) +
	                             Chapter("4000", "5000", Title(kStart + 50)));
}

TEST_CASE("chapters: a threshold of 0 keeps a single chapter")
{
	ChapterList list;
	Frame(list, kStart, 0);
	Frame(list, kStart + 100, 0);
	CHECK(list.Metadata() == ";FFMETADATA1\n" + Chapter("0", "2000", Title(kStart)));
}

TEST_CASE("chapters: a tape without dates has one numbered chapter")
{
	ChapterList list;
	Frame(list, 0);
	Frame(list, 0);
	CHECK(list.Metadata() == ";FFMETADATA1\n" + Chapter("0", "2000", "Chapter 1"));
}

TEST_CASE("chapters: a frame without a date is no boundary, and the first date names the chapter")
{
	ChapterList list;
	Frame(list, 0);
	Frame(list, kStart);
	Frame(list, 0);
	Frame(list, kStart + 1);
	CHECK(list.Metadata() == ";FFMETADATA1\n" + Chapter("0", "4000", Title(kStart)));
}

TEST_CASE("chapters: frames that aren't kept don't look like jumps")
{
	ChapterList list;
	// Every 100th frame of 25 a second: 4 seconds apart, but each frame is seen.
	for (int i = 0; i < 300; ++i) {
		list.Observe(kStart + i / 25, 1);
		if (i % 100 == 0) {
			list.Written(kSecond);
		}
	}
	CHECK(list.Metadata() == ";FFMETADATA1\n" + Chapter("0", "3000", Title(kStart)));
}

TEST_CASE("chapters: a jump on a frame that isn't kept starts the chapter at the next kept one")
{
	ChapterList list;
	Frame(list, kStart);
	list.Observe(kStart + 100, 1);
	list.Observe(kStart + 200, 1); // two jumps before the next kept frame: still one chapter
	Frame(list, kStart + 200);
	CHECK(list.Metadata() ==
	      ";FFMETADATA1\n" + Chapter("0", "1000", Title(kStart)) + Chapter("1000", "2000", Title(kStart + 200)));
}

TEST_CASE("chapters: the list is named after the video")
{
	CHECK(windv::ChapterListFilename(L"D:\\dv\\tape.05-08-14.00.avi") == L"D:\\dv\\tape.05-08-14.00.chapters.txt");
	CHECK(windv::ChapterListFilename(L"D:\\dv.old\\tape") == L"D:\\dv.old\\tape.chapters.txt");
}
