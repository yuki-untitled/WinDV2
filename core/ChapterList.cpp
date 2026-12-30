// ChapterList.cpp : where the scenes of a capture start, written as an FFmpeg metadata file
//
// Spec: docs/spec/chapters.md

#include "ChapterList.h"

#include "TimeFormat.h"

namespace windv {

namespace {

constexpr std::int64_t kTicksPerMillisecond = 10'000;

// Recording dates and chapter numbers are plain ASCII.
std::string Narrow(const std::wstring& text)
{
	std::string narrow;
	narrow.reserve(text.size());
	for (const wchar_t c : text) {
		narrow += static_cast<char>(c);
	}
	return narrow;
}

} // namespace

void ChapterList::Observe(std::time_t recorded, int threshold)
{
	const auto change = m_tracker.Update(recorded);
	if (threshold > 0 && change.jump > threshold) {
		m_newScene = true;
	}
}

void ChapterList::Written(std::int64_t duration)
{
	if (m_newScene) {
		m_newScene = false;
		m_chapters.push_back({m_length, 0});
	}
	if (m_chapters.back().recorded == 0) {
		m_chapters.back().recorded = m_tracker.Current();
	}
	m_length += duration;
}

std::string ChapterList::Metadata() const
{
	std::string text = ";FFMETADATA1\n";
	for (std::size_t i = 0; i < m_chapters.size(); ++i) {
		const Chapter& chapter = m_chapters[i];
		const std::int64_t end = i + 1 < m_chapters.size() ? m_chapters[i + 1].start : m_length;
		std::string title =
		    chapter.recorded > 0 ? Narrow(FormatTime(L"%Y-%m-%d %H:%M:%S", chapter.recorded)) : std::string();
		if (title.empty()) {
			title = "Chapter " + std::to_string(i + 1);
		}
		text += "[CHAPTER]\nTIMEBASE=1/1000\n";
		text += "START=" + std::to_string(chapter.start / kTicksPerMillisecond) + "\n";
		text += "END=" + std::to_string(end / kTicksPerMillisecond) + "\n";
		text += "title=" + title + "\n";
	}
	return text;
}

std::wstring ChapterListFilename(const std::wstring& videoFile)
{
	const std::size_t slash = videoFile.find_last_of(L"\\/:");
	const std::size_t dot = videoFile.rfind(L'.');
	const bool hasExtension = dot != std::wstring::npos && (slash == std::wstring::npos || dot > slash);
	return (hasExtension ? videoFile.substr(0, dot) : videoFile) + L".chapters.txt";
}

} // namespace windv
