import { useEffect, useRef, useState } from 'react';
import { MONITORING_CONFIG } from '../config/monitoringConfig';
import {
  createFacePresenceStateMachine,
  loadLocalFaceDetector,
} from '../utils/facePresenceMonitor';

/**
 * Manages opt-in webcam stream and local browser face-presence detection during an active attempt.
 * Stops all MediaStream tracks and closes the detector on unmount or when disabled.
 * Never uploads raw video or images.
 */
export function useWebcamMonitoring({ enabled, videoRef, onMonitoringEvent }) {
  const [cameraState, setCameraState] = useState(enabled ? 'requesting' : 'idle');
  const [detectorState, setDetectorState] = useState('idle'); // 'idle' | 'loading' | 'ready' | 'unavailable'
  const [cameraWarning, setCameraWarning] = useState('');

  const streamRef = useRef(null);
  const detectorRef = useRef(null);
  const stateMachineRef = useRef(createFacePresenceStateMachine(MONITORING_CONFIG));
  const onEventRef = useRef(onMonitoringEvent);
  onEventRef.current = onMonitoringEvent;

  useEffect(() => {
    if (!enabled) {
      return undefined;
    }

    let cancelled = false;
    let sampleInterval = null;

    function cleanupResources() {
      if (sampleInterval) {
        clearInterval(sampleInterval);
        sampleInterval = null;
      }
      if (streamRef.current) {
        for (const track of streamRef.current.getTracks()) {
          track.stop();
        }
        streamRef.current = null;
      }
      if (detectorRef.current && typeof detectorRef.current.close === 'function') {
        try {
          detectorRef.current.close();
        } catch {
          // Ignore detector cleanup errors
        }
        detectorRef.current = null;
      }
    }

    async function startCameraAndDetector() {
      if (!navigator?.mediaDevices?.getUserMedia) {
        setCameraState('unsupported');
        setCameraWarning('Camera API is not supported in this browser.');
        onEventRef.current?.('CameraUnavailable', 'mediaDevices.getUserMedia unsupported');
        return;
      }

      setCameraState('requesting');
      try {
        const stream = await navigator.mediaDevices.getUserMedia({
          video: { facingMode: 'user', width: { ideal: 320 }, height: { ideal: 240 } },
          audio: false,
        });

        if (cancelled) {
          for (const track of stream.getTracks()) track.stop();
          return;
        }

        streamRef.current = stream;
        if (videoRef?.current) {
          videoRef.current.srcObject = stream;
          videoRef.current.play?.().catch(() => {});
        }

        const [videoTrack] = stream.getVideoTracks();
        if (!videoTrack || videoTrack.readyState !== 'live') {
          setCameraState('unavailable');
          setCameraWarning('Camera temporarily unavailable.');
          onEventRef.current?.('CameraUnavailable', 'No live video track');
          return;
        }

        videoTrack.onended = () => {
          if (!cancelled) {
            setCameraState('unavailable');
            setCameraWarning('Camera temporarily unavailable.');
            onEventRef.current?.('CameraUnavailable', 'Video track ended');
          }
        };

        setCameraState('ready');
        setDetectorState('loading');

        const { detector } = await loadLocalFaceDetector(MONITORING_CONFIG);
        if (cancelled) {
          detector?.close?.();
          return;
        }

        if (!detector) {
          setDetectorState('unavailable');
          return;
        }

        detectorRef.current = detector;
        setDetectorState('ready');

        sampleInterval = setInterval(() => {
          const videoEl = videoRef?.current;
          if (!videoEl || !detectorRef.current || videoEl.readyState < 2) {
            return;
          }

          try {
            const result = detectorRef.current.detectForVideo(videoEl, performance.now());
            const faceCount = result?.detections?.length ?? 0;
            const outcome = stateMachineRef.current.processSample(faceCount, Date.now());

            if (outcome.conditionCleared) {
              setCameraWarning('');
            } else if (outcome.warning) {
              setCameraWarning(outcome.warning);
            }

            if (outcome.event) {
              onEventRef.current?.(
                outcome.event.eventType,
                outcome.event.details,
                outcome.event.durationSeconds
              );
            }
          } catch {
            // Ignore transient frame inference errors; never crash the exam runner.
          }
        }, MONITORING_CONFIG.FACE_SAMPLE_INTERVAL_MS);
      } catch (err) {
        if (cancelled) return;
        const name = err?.name || '';
        if (name === 'NotAllowedError' || name === 'PermissionDeniedError') {
          setCameraState('denied');
          setCameraWarning('Camera permission denied.');
          onEventRef.current?.('CameraPermissionDenied', name);
        } else if (name === 'NotFoundError' || name === 'DevicesNotFoundError') {
          setCameraState('missing');
          setCameraWarning('No camera device found.');
          onEventRef.current?.('CameraUnavailable', name);
        } else {
          setCameraState('unavailable');
          setCameraWarning('Camera temporarily unavailable.');
          onEventRef.current?.('CameraUnavailable', name || 'getUserMedia failed');
        }
      }
    }

    startCameraAndDetector();

    return () => {
      cancelled = true;
      cleanupResources();
    };
  }, [enabled, videoRef]);

  return {
    cameraState,
    detectorState,
    cameraWarning,
  };
}
