import { useCallback, useEffect, useRef, useState } from 'react';
import { api } from '../api/client';
import { MONITORING_CONFIG } from '../config/monitoringConfig';

const EVENT_MESSAGES = {
  TabHidden: 'Tab switch or minimized browser detected and logged.',
  WindowBlur: 'Exam window lost focus. This activity has been logged.',
  WindowFocus: '',
  FullscreenExit: 'Fullscreen mode was exited. This activity has been logged.',
  CopyAttempt: 'Copy action detected and logged.',
  PasteAttempt: 'Paste action detected and logged.',
  ContextMenu: 'Context menu (right-click) detected and logged.',
  CameraPermissionDenied: 'Camera permission was denied. This has been logged for review.',
  CameraUnavailable: 'Camera temporarily unavailable.',
  FaceAbsent: 'Face not detected. Please return to the camera frame.',
  MultipleFaces: 'Multiple faces detected. Please ensure you are taking the exam alone.',
};

function generateClientEventId() {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID();
  }
  return 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, (c) => {
    const r = (Math.random() * 16) | 0;
    const v = c === 'x' ? r : (r & 0x3) | 0x8;
    return v.toString(16);
  });
}

/**
 * Attaches non-blocking browser activity listeners during an active InProgress attempt.
 * Includes an idempotent offline retry queue and full listener cleanup.
 */
export function useExamMonitoring({ attemptId, enabled }) {
  const [warningMessage, setWarningMessage] = useState('');
  const [loggedCount, setLoggedCount] = useState(0);
  const [isFullscreen, setIsFullscreen] = useState(() => Boolean(document.fullscreenElement));

  const lastSentAtRef = useRef({});
  const wasFullscreenRef = useRef(Boolean(document.fullscreenElement));
  const retryQueueRef = useRef([]);
  const flushingRef = useRef(false);

  const flushRetryQueue = useCallback(async () => {
    if (!enabled || !attemptId || flushingRef.current || retryQueueRef.current.length === 0) {
      return;
    }

    flushingRef.current = true;
    const snapshot = [...retryQueueRef.current];
    try {
      await api.logActivityBatch(attemptId, snapshot);
      retryQueueRef.current = retryQueueRef.current.slice(snapshot.length);
    } catch {
      // Keep queued events for next online/interval retry; never block exam flow.
    } finally {
      flushingRef.current = false;
    }
  }, [attemptId, enabled]);

  const reportEvent = useCallback(
    (eventType, details = null, durationSeconds = null) => {
      if (!enabled || !attemptId) return;

      const now = Date.now();
      const last = lastSentAtRef.current[eventType] || 0;
      if (now - last < MONITORING_CONFIG.CLIENT_COOLDOWN_MS) {
        return;
      }
      lastSentAtRef.current[eventType] = now;

      const msg = EVENT_MESSAGES[eventType];
      if (msg) {
        setWarningMessage(msg);
      }
      if (eventType !== 'WindowFocus') {
        setLoggedCount((c) => c + 1);
      }

      const clientEventId = generateClientEventId();

      api.logActivity(attemptId, eventType, details, clientEventId, durationSeconds).catch((err) => {
        // Queue only transient network/server errors; skip 4xx permanent rejections.
        if (!err?.status || err.status >= 500) {
          if (retryQueueRef.current.length < MONITORING_CONFIG.MAX_QUEUED_EVENTS) {
            retryQueueRef.current.push({
              eventType,
              details,
              clientEventId,
              durationSeconds,
            });
          }
        }
      });
    },
    [attemptId, enabled]
  );

  useEffect(() => {
    if (!enabled || !attemptId) return undefined;

    function handleVisibilityChange() {
      if (document.hidden) {
        reportEvent('TabHidden', 'document.hidden=true');
      }
    }

    function handleWindowBlur() {
      reportEvent('WindowBlur', 'window.blur');
    }

    function handleWindowFocus() {
      reportEvent('WindowFocus', 'window.focus');
    }

    function handleFullscreenChange() {
      const currentlyFullscreen = Boolean(document.fullscreenElement);
      setIsFullscreen(currentlyFullscreen);

      if (wasFullscreenRef.current && !currentlyFullscreen) {
        reportEvent('FullscreenExit', 'Exited fullscreen');
      }
      wasFullscreenRef.current = currentlyFullscreen;
    }

    function handleCopy() {
      reportEvent('CopyAttempt', 'document.copy');
    }

    function handlePaste() {
      reportEvent('PasteAttempt', 'document.paste');
    }

    function handleContextMenu() {
      reportEvent('ContextMenu', 'document.contextmenu');
    }

    function handleOnline() {
      flushRetryQueue();
    }

    document.addEventListener('visibilitychange', handleVisibilityChange);
    window.addEventListener('blur', handleWindowBlur);
    window.addEventListener('focus', handleWindowFocus);
    document.addEventListener('fullscreenchange', handleFullscreenChange);
    document.addEventListener('copy', handleCopy);
    document.addEventListener('paste', handlePaste);
    document.addEventListener('contextmenu', handleContextMenu);
    window.addEventListener('online', handleOnline);

    const retryTimer = setInterval(flushRetryQueue, MONITORING_CONFIG.RETRY_FLUSH_INTERVAL_MS);

    return () => {
      document.removeEventListener('visibilitychange', handleVisibilityChange);
      window.removeEventListener('blur', handleWindowBlur);
      window.removeEventListener('focus', handleWindowFocus);
      document.removeEventListener('fullscreenchange', handleFullscreenChange);
      document.removeEventListener('copy', handleCopy);
      document.removeEventListener('paste', handlePaste);
      document.removeEventListener('contextmenu', handleContextMenu);
      window.removeEventListener('online', handleOnline);
      clearInterval(retryTimer);
    };
  }, [attemptId, enabled, flushRetryQueue, reportEvent]);

  const enterFullscreen = useCallback(async () => {
    try {
      if (!document.fullscreenElement && document.documentElement.requestFullscreen) {
        await document.documentElement.requestFullscreen();
      }
    } catch {
      // Ignore if browser blocks fullscreen outside user gesture
    }
  }, []);

  const dismissWarning = useCallback(() => {
    setWarningMessage('');
  }, []);

  return {
    warningMessage,
    setWarningMessage,
    loggedCount,
    isFullscreen,
    enterFullscreen,
    dismissWarning,
    reportEvent,
    flushRetryQueue,
  };
}
