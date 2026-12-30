// Monitor.cpp : on-screen DV preview

#include "DShowBase.h"
#include "Monitor.h"

#include "ComApartment.h"
#include "DShowError.h"

#include <cmath>

namespace {

void SetDVDecoding(IGraphBuilder* graph, bool fullResolution)
{
	CComPtr<IBaseFilter> decoder;
	if (graph->FindFilterByName(L"DV Video Decoder", &decoder) != S_OK) {
		return;
	}
	if (CComQIPtr<IIPDVDec> dvDec = decoder) {
		dvDec->put_IPDisplay(fullResolution ? DVDECODERRESOLUTION_720x480 : DVDECODERRESOLUTION_360x240);
	}
}

// Maps a 0-100 volume percentage (and mute) to IBasicAudio's -10000..0
// hundredths-of-a-decibel attenuation range.
long VolumeToDb(int percent, bool mute)
{
	if (mute || percent <= 0) {
		return -10000;
	}
	const double fraction = (std::min)(100, percent) / 100.0;
	return (std::max)(-10000L, static_cast<long>(2000.0 * std::log10(fraction)));
}

} // namespace

CMonitor::CMonitor(HWND hWnd, const CMediaType& type) : COutputGraph(type), m_hWnd(hWnd)
{
	CheckHR(m_FG.QueryInterface(&m_VW), L"Can't get IVideoWindow");

	CComPtr<IBaseFilter> splitter;
	CheckHR(splitter.CoCreateInstance(CLSID_DVSplitter), L"Can't create the DV splitter");
	CheckHR(m_FG->AddFilter(splitter, L"DV splitter"), L"Can't add the DV splitter");
	CheckHR(m_GB->RenderStream(nullptr, &MEDIATYPE_Interleaved, m_outputFilterRef, nullptr, splitter),
	        L"Can't connect the DV splitter");
	CheckHR(m_GB->RenderStream(nullptr, &MEDIATYPE_Video, splitter, nullptr, nullptr),
	        L"Can't build the preview (is a DV decoder installed?)");
	if (SUCCEEDED(m_GB->RenderStream(nullptr, &MEDIATYPE_Audio, splitter, nullptr, nullptr))) {
		m_FG.QueryInterface(&m_BA); // best-effort; audio stays optional like the picture
	}
	SetDVDecoding(m_FG, false);
	m_VW->put_Owner(reinterpret_cast<OAHWND>(m_hWnd));
	m_VW->put_WindowStyle(WS_CHILD | WS_CLIPSIBLINGS | WS_CLIPCHILDREN);
	Resize();
	CheckSucceeded(m_MC->Run(), L"Can't start the preview");

	m_thread = std::jthread([this](std::stop_token stop) { MonitoringThread(stop); });
}

CMonitor::~CMonitor()
{
	m_thread.request_stop();
	// Stopping the graph decommits the allocator, which releases the thread if
	// it is blocked in GetDeliveryBuffer.
	m_MC->Stop();
	if (m_thread.joinable()) {
		m_thread.join();
	}

	m_VW->put_Visible(OAFALSE);
	m_VW->put_Owner(0);
}

void CMonitor::Resize()
{
	RECT rect{};
	::GetClientRect(m_hWnd, &rect);
	const long cx = rect.right - rect.left;
	const long cy = rect.bottom - rect.top;

	// Largest 4:3 rectangle, centred.
	const long w = (std::min)(cx, cy * 4 / 3);
	const long h = (std::min)(cy, cx * 3 / 4);
	m_VW->SetWindowPosition((cx - w) / 2, (cy - h) / 2, w, h);
}

void CMonitor::SetVolume(int volumePercent, bool mute)
{
	if (!m_BA || (volumePercent == m_appliedVolume && mute == m_appliedMute)) {
		return;
	}
	m_appliedVolume = volumePercent;
	m_appliedMute = mute;
	m_BA->put_Volume(VolumeToDb(volumePercent, mute));
}

void CMonitor::HandleFrame(REFERENCE_TIME /*duration*/, std::span<const BYTE> frame)
{
	{
		std::scoped_lock lock(m_mutex);
		// Replaces a frame the renderer hasn't got to yet.
		m_next.assign(frame.begin(), frame.end());
		m_hasNext = true;
	}
	m_filled.notify_one();
}

void CMonitor::MonitoringThread(std::stop_token stop)
{
	ComApartment com;
	std::mutex sleepMutex;
	std::condition_variable_any sleeper;
	const auto sleepFor = [&](ULONGLONG ms) {
		std::unique_lock lock(sleepMutex);
		sleeper.wait_for(lock, stop, std::chrono::milliseconds(ms), [] { return false; });
	};

	// Every frame the renderer can keep up with is shown. Capture never waits for
	// the preview: HandleFrame only leaves the newest frame here. One that arrives
	// while the previous frame is still being delivered is shown next, not lost.
	// Spec: docs/spec/preview.md
	std::vector<BYTE> frame;
	while (!stop.stop_requested()) {
		CComPtr<IMediaSample> sample;
		if (GetDeliveryBuffer(&sample) != S_OK) {
			sleepFor(100);
			continue;
		}

		{
			std::unique_lock lock(m_mutex);
			if (!m_filled.wait(lock, stop, [this] { return m_hasNext; })) {
				return;
			}
			frame.swap(m_next);
			m_hasNext = false;
		}

		BYTE* data = nullptr;
		if (frame.size() > static_cast<std::size_t>(sample->GetSize()) || FAILED(sample->GetPointer(&data))) {
			continue;
		}
		std::copy(frame.begin(), frame.end(), data);
		sample->SetActualDataLength(static_cast<long>(frame.size()));
		sample->SetSyncPoint(TRUE);
		Deliver(sample);
	}
}
