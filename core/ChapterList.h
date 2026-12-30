// ChapterList.h : where the scenes of a capture start, written as an FFmpeg metadata file
//
// Spec: docs/spec/chapters.md
#pragma once

#include "CaptureRules.h"

#include <cstdint>
#include <ctime>
#include <string>
#include <vector>

namespace windv {

// The chapters of one capture file. A chapter starts with the file and wherever
// the camcorder's recording time jumps.
class ChapterList {
public:
	// Call for every frame of the capture, including ones that aren't kept (every
	// Nth frame), so a jump is measured between neighbouring frames. recorded is 0
	// for a frame without a date; a threshold of 0 or less never starts a chapter.
	void Observe(std::time_t recorded, int threshold);

	// Call, after Observe, for each frame written to the file. Times are in 100 ns units.
	void Written(std::int64_t duration);

	bool Empty() const { return m_chapters.empty(); }

	// The file's contents (FFMETADATA1, UTF-8), one chapter after the other.
	std::string Metadata() const;

private:
	struct Chapter {
		std::int64_t start = 0;
		std::time_t recorded = 0; // the first date seen in it, or 0
	};

	RecordingTimeTracker m_tracker;
	std::vector<Chapter> m_chapters;
	std::int64_t m_length = 0;
	bool m_newScene = true;
};

// "D:\dv\tape.00.avi" gives "D:\dv\tape.00.chapters.txt".
std::wstring ChapterListFilename(const std::wstring& videoFile);

} // namespace windv
