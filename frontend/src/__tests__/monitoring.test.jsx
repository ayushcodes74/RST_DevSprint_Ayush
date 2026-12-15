import { act, fireEvent, render, renderHook, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { api } from '../api/client';
import ExamRunnerView from '../components/ExamRunnerView';
import { MONITORING_CONFIG } from '../config/monitoringConfig';
import { useExamMonitoring } from '../hooks/useExamMonitoring';
import { useWebcamMonitoring } from '../hooks/useWebcamMonitoring';
import { createFacePresenceStateMachine } from '../utils/facePresenceMonitor';
import * as facePresenceModule from '../utils/facePresenceMonitor';

afterEach(() => {
  vi.restoreAllMocks();
});

describe('createFacePresenceStateMachine', () => {
  it('applies grace period and cooldown for FaceAbsent and clears on 1 face', () => {
    const sm = createFacePresenceStateMachine({
      ...MONITORING_CONFIG,
      FACE_ABSENT_GRACE_MS: 5000,
      FACE_EVENT_COOLDOWN_MS: 10000,
      MULTIPLE_FACES_CONSECUTIVE_THRESHOLD: 2,
    });

    // At t=1000, 0 faces -> starts grace timer, no event yet
    expect(sm.processSample(0, 1000).event).toBeNull();
    // At t=4000, still within 5000ms grace
    expect(sm.processSample(0, 4000).event).toBeNull();
    // At t=6500, grace exceeded -> emits FaceAbsent
    const res = sm.processSample(0, 6500);
    expect(res.event?.eventType).toBe('FaceAbsent');
    expect(res.warning).toContain('Face not detected');
    // At t=8000, within 10000ms cooldown -> suppressed
    expect(sm.processSample(0, 8000).event).toBeNull();
    // Returning to 1 face clears condition
    const cleared = sm.processSample(1, 9000);
    expect(cleared.conditionCleared).toBe(true);
    expect(sm.getActiveCondition()).toBeNull();
  });

  it('requires consecutive threshold for MultipleFaces and respects cooldown', () => {
    const sm = createFacePresenceStateMachine({
      ...MONITORING_CONFIG,
      MULTIPLE_FACES_CONSECUTIVE_THRESHOLD: 2,
      FACE_EVENT_COOLDOWN_MS: 10000,
    });

    // First sample with 2 faces -> below threshold
    expect(sm.processSample(2, 1000).event).toBeNull();
    // Second consecutive sample -> emits MultipleFaces
    const res = sm.processSample(2, 2500);
    expect(res.event?.eventType).toBe('MultipleFaces');
    expect(res.warning).toContain('Multiple faces detected');
    // Within cooldown -> no duplicate emit
    expect(sm.processSample(3, 5000).event).toBeNull();
  });
});

describe('useExamMonitoring', () => {
  it('queues failed events on network loss, flushes on online, and cleans up listeners', async () => {
    const logSpy = vi
      .spyOn(api, 'logActivity')
      .mockRejectedValueOnce(new Error('Network down'));
    const batchSpy = vi.spyOn(api, 'logActivityBatch').mockResolvedValue([]);

    const { unmount } = renderHook(() =>
      useExamMonitoring({ attemptId: 'attempt-1', enabled: true })
    );

    await act(async () => {
      document.dispatchEvent(new Event('copy'));
      await Promise.resolve();
    });

    expect(logSpy).toHaveBeenCalledTimes(1);

    await act(async () => {
      window.dispatchEvent(new Event('online'));
      await Promise.resolve();
    });

    expect(batchSpy).toHaveBeenCalledTimes(1);
    expect(batchSpy.mock.calls[0][1][0].eventType).toBe('CopyAttempt');
    expect(batchSpy.mock.calls[0][1][0].clientEventId).toBeTruthy();

    // Unmount removes listeners so subsequent events do not trigger calls
    unmount();
    logSpy.mockClear();
    document.dispatchEvent(new Event('paste'));
    expect(logSpy).not.toHaveBeenCalled();
  });
});

describe('useWebcamMonitoring (mocked hardware)', () => {
  it('handles permission granted, cleans up tracks on unmount, and handles detector load failure', async () => {
    const stopMock = vi.fn();
    const fakeStream = {
      getTracks: () => [{ stop: stopMock }],
      getVideoTracks: () => [{ readyState: 'live', onended: null }],
    };

    Object.defineProperty(navigator, 'mediaDevices', {
      configurable: true,
      value: { getUserMedia: vi.fn().mockResolvedValue(fakeStream) },
    });

    vi.spyOn(facePresenceModule, 'loadLocalFaceDetector').mockResolvedValue({
      detector: null,
      error: 'WASM failed',
    });

    const videoRef = { current: { srcObject: null, play: vi.fn().mockResolvedValue() } };
    const { result, unmount } = renderHook(() =>
      useWebcamMonitoring({
        enabled: true,
        videoRef,
        onMonitoringEvent: vi.fn(),
      })
    );

    await waitFor(() => expect(result.current.cameraState).toBe('ready'));
    expect(result.current.detectorState).toBe('unavailable');

    unmount();
    expect(stopMock).toHaveBeenCalledTimes(1);
  });

  it('handles permission denied and missing camera gracefully', async () => {
    const onEvent = vi.fn();
    const deniedErr = new Error('Denied');
    deniedErr.name = 'NotAllowedError';

    Object.defineProperty(navigator, 'mediaDevices', {
      configurable: true,
      value: { getUserMedia: vi.fn().mockRejectedValue(deniedErr) },
    });

    const videoRef = { current: null };
    const { result, rerender } = renderHook(
      ({ enabled }) =>
        useWebcamMonitoring({
          enabled,
          videoRef,
          onMonitoringEvent: onEvent,
        }),
      { initialProps: { enabled: true } }
    );

    await waitFor(() => expect(result.current.cameraState).toBe('denied'));
    expect(onEvent).toHaveBeenCalledWith('CameraPermissionDenied', 'NotAllowedError');

    const missingErr = new Error('Missing');
    missingErr.name = 'NotFoundError';
    navigator.mediaDevices.getUserMedia = vi.fn().mockRejectedValue(missingErr);

    rerender({ enabled: false });
    rerender({ enabled: true });

    await waitFor(() => expect(result.current.cameraState).toBe('missing'));
  });
});

describe('ExamRunnerView regression', () => {
  it('allows answering, autosaving, and submitting even if monitoring is active', async () => {
    vi.spyOn(api, 'getHealth').mockResolvedValue({ timestampUtc: new Date().toISOString() });
    const saveSpy = vi.spyOn(api, 'saveAnswer').mockResolvedValue({
      questionId: 'q1',
      selectedOption: 'B',
      updatedAtUtc: new Date().toISOString(),
    });
    const submitSpy = vi.spyOn(api, 'submitAttempt').mockResolvedValue({
      attemptId: 'att-1',
      obtainedMarks: 5,
      totalMarks: 5,
      percentage: 100,
      isPassed: true,
    });
    vi.spyOn(api, 'logActivity').mockRejectedValue(new Error('Monitoring offline'));

    const onSubmitted = vi.fn();

    render(
      <ExamRunnerView
        initialAttempt={{
          id: 'att-1',
          examinationId: 'ex-1',
          examinationTitle: 'Test Exam',
          subjectName: 'CS',
          status: 'InProgress',
          startedAtUtc: new Date().toISOString(),
          deadlineUtc: new Date(Date.now() + 600000).toISOString(),
          durationMinutes: 10,
          totalMarks: 5,
          passingMarks: 3,
          requireCameraMonitoring: false,
          questions: [
            {
              id: 'q1',
              questionOrder: 1,
              prompt: 'Pick B',
              optionA: 'Opt A',
              optionB: 'Opt B',
              optionC: 'Opt C',
              optionD: 'Opt D',
              marks: 5,
              difficulty: 'Easy',
            },
          ],
          savedAnswers: [],
        }}
        initialServerOffsetMs={0}
        onSubmitted={onSubmitted}
        onExitToDashboard={vi.fn()}
      />
    );

    fireEvent.click(screen.getByRole('radio', { name: /Opt B/i }));
    await waitFor(() => expect(saveSpy).toHaveBeenCalledWith('att-1', 'q1', 'B'));
    await waitFor(() => expect(screen.getByText('Saved')).toBeTruthy());

    fireEvent.click(screen.getByRole('button', { name: 'Submit Exam' }));
    fireEvent.click(screen.getByRole('button', { name: 'Confirm & Submit' }));

    await waitFor(() => expect(submitSpy).toHaveBeenCalledWith('att-1'));
    expect(onSubmitted).toHaveBeenCalledTimes(1);
  });
});
