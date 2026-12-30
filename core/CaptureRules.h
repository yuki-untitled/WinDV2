// CaptureRules.h : the per-frame decisions of a capture - scenes, file splits, frame skipping, length
//
// Spec: docs/spec/refactoring.md
#pragma once

#include "TimeFormat.h"

#include <cstdint>
#include <ctime>

namespace windv {

// Follows the camcorder's recording timestamp from frame to frame.
class RecordingTimeTracker {
public:
	struct Change {
		bool changed = false; // the timestamp differs from the previous frame's
		std::time_t jump = 0; // seconds from the last valid timestamp, either way
	};

	// time is 0 for a frame without a valid timestamp; such a frame doesn't
	// replace the last valid one that the next jump is measured from.
	Change Update(std::time_t time)
	{
		Change change;
		if (time == m_current) {
			return change;
		}
		change.changed = true;
		if (time > 0) {
			if (m_lastValid > 0) {
				change.jump = time > m_lastValid ? time - m_lastValid : m_lastValid - time;
			}
			m_lastValid = time;
		}
		m_current = time;
		return change;
	}

	// The latest frame's timestamp, or 0.
	std::time_t Current() const { return m_current; }

private:
	std::time_t m_current = 0;
	std::time_t m_lastValid = 0;
};

// Whether the file being written is complete: it is full, or a new scene began.
// threshold is in seconds; 0 or less never splits on scenes.
inline bool ShouldStartNewFile(long framesInFile, long maxFrames, std::time_t jump, int threshold)
{
	return framesInFile >= maxFrames || (threshold > 0 && jump > threshold);
}

// Whether time is on another local day than the file's recording date. A time
// that isn't known (0) is never another day.
// Spec: docs/spec/split-by-day.md
inline bool IsOtherRecordingDay(std::time_t fileTime, std::time_t time)
{
	return fileTime > 0 && time > 0 && FormatTime(L"%Y%m%d", fileTime) != FormatTime(L"%Y%m%d", time);
}

// Keeps every Nth frame, starting with the first one (index 0).
inline bool ShouldKeepFrame(long index, int everyNth)
{
	return index % (everyNth > 1 ? everyNth : 1) == 0;
}

// Both times in 100 ns units; a limit of 0 means no limit.
inline bool ReachedCaptureLength(std::int64_t captured, std::int64_t limit)
{
	return limit != 0 && captured >= limit;
}

} // namespace windv
