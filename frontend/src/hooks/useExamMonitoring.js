import { useCallback, useEffect, useRef, useState } from 'react';
import { api } from '../api/client';

const CLIENT_COOLDOWN_MS = 2000;

const EVENT_MESSAGES = {
  TabHidden: 'Tab switch or minimized browser detected and logged.',
  WindowBlur: 'Exam window lost focus. This activity has been logged.',
  FullscreenExit: 'Fullscreen mode was exited. This activity has been logged.',
  CopyAttempt: 'Copy action detected and logged.',
  PasteAttempt: 'Paste action detected and logged.',
  ContextMenu: 'Context menu (right-click) detected and logged.',
};

/**
 * Attaches non-blocking browser activity listeners during an active InProgress attempt.
 * Cleans up all listeners on unmount or when monitoring is disabled.
 */
export function useExamMonitoring({ attemptId, enabled }) {
  const [warningMessage, setWarningMessage] = useState('');
  const [loggedCount, setLoggedCount] = useState(0);
  const [isFullscreen, setIsFullscreen] = useState(() => Boolean(document.fullscreenElement));

  const lastSentAtRef = useRef({});
  const wasFullscreenRef = useRef(Boolean(document.fullscreenElement));

  const reportEvent = useCallback(
    (eventType, details = null) => {
      if (!enabled || !attemptId) return;

      const now = Date.now();
      const last = lastSentAtRef.current[eventType] || 0;
      if (now - last < CLIENT_COOLDOWN_MS) {
        return;
      }
      lastSentAtRef.current[eventType] = now;

      setWarningMessage(EVENT_MESSAGES[eventType] || 'Browser activity detected and logged.');
      setLoggedCount((c) => c + 1);

      // Fire-and-forget: monitoring failures must never block autosave or submission.
      api.logActivity(attemptId, eventType, details).catch(() => {});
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

    document.addEventListener('visibilitychange', handleVisibilityChange);
    window.addEventListener('blur', handleWindowBlur);
    document.addEventListener('fullscreenchange', handleFullscreenChange);
    document.addEventListener('copy', handleCopy);
    document.addEventListener('paste', handlePaste);
    document.addEventListener('contextmenu', handleContextMenu);

    return () => {
      document.removeEventListener('visibilitychange', handleVisibilityChange);
      window.removeEventListener('blur', handleWindowBlur);
      document.removeEventListener('fullscreenchange', handleFullscreenChange);
      document.removeEventListener('copy', handleCopy);
      document.removeEventListener('paste', handlePaste);
      document.removeEventListener('contextmenu', handleContextMenu);
    };
  }, [attemptId, enabled, reportEvent]);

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
    loggedCount,
    isFullscreen,
    enterFullscreen,
    dismissWarning,
  };
}
