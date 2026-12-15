import { MONITORING_CONFIG } from '../config/monitoringConfig';

/**
 * Pure state machine evaluating face-count samples with grace periods and cooldowns.
 * Never claims cheating; emits review signals and user-facing warnings only.
 */
export function createFacePresenceStateMachine(config = MONITORING_CONFIG) {
  let faceAbsentSinceMs = null;
  let multipleFacesStreak = 0;
  let lastAbsentEmitMs = null;
  let lastMultipleEmitMs = null;
  let activeCondition = null; // null | 'FaceAbsent' | 'MultipleFaces'

  return {
    processSample(faceCount, nowMs = Date.now()) {
      if (faceCount === 1) {
        faceAbsentSinceMs = null;
        multipleFacesStreak = 0;
        activeCondition = null;
        return { event: null, warning: '', conditionCleared: true };
      }

      if (faceCount === 0) {
        multipleFacesStreak = 0;
        if (faceAbsentSinceMs === null) {
          faceAbsentSinceMs = nowMs;
        }

        const absentElapsedMs = nowMs - faceAbsentSinceMs;
        if (absentElapsedMs >= config.FACE_ABSENT_GRACE_MS) {
          activeCondition = 'FaceAbsent';
          const warning = 'Face not detected. Please return to the camera frame.';
          if (lastAbsentEmitMs === null || nowMs - lastAbsentEmitMs >= config.FACE_EVENT_COOLDOWN_MS) {
            lastAbsentEmitMs = nowMs;
            return {
              event: {
                eventType: 'FaceAbsent',
                durationSeconds: Math.round(absentElapsedMs / 1000),
                details: `No face visible for ${Math.round(absentElapsedMs / 1000)}s`,
              },
              warning,
              conditionCleared: false,
            };
          }
          return { event: null, warning, conditionCleared: false };
        }

        return { event: null, warning: '', conditionCleared: false };
      }

      // faceCount > 1
      faceAbsentSinceMs = null;
      multipleFacesStreak += 1;

      if (multipleFacesStreak >= config.MULTIPLE_FACES_CONSECUTIVE_THRESHOLD) {
        activeCondition = 'MultipleFaces';
        const warning = 'Multiple faces detected. Please ensure you are taking the exam alone.';
        if (lastMultipleEmitMs === null || nowMs - lastMultipleEmitMs >= config.FACE_EVENT_COOLDOWN_MS) {
          lastMultipleEmitMs = nowMs;
          return {
            event: {
              eventType: 'MultipleFaces',
              durationSeconds: null,
              details: `${faceCount} faces detected in frame`,
            },
            warning,
            conditionCleared: false,
          };
        }
        return { event: null, warning, conditionCleared: false };
      }

      return { event: null, warning: '', conditionCleared: false };
    },

    getActiveCondition() {
      return activeCondition;
    },
  };
}

/**
 * Loads MediaPipe FaceDetector locally in the browser.
 * Returns { detector, error } and never throws into the exam UI.
 */
export async function loadLocalFaceDetector(config = MONITORING_CONFIG) {
  try {
    const vision = await import('@mediapipe/tasks-vision');
    const filesetResolver = await vision.FilesetResolver.forVisionTasks(config.MEDIAPIPE_WASM_ROOT);
    const detector = await vision.FaceDetector.createFromOptions(filesetResolver, {
      baseOptions: {
        modelAssetPath: config.MEDIAPIPE_FACE_MODEL_URL,
      },
      runningMode: 'VIDEO',
      minDetectionConfidence: 0.5,
    });
    return { detector, error: null };
  } catch (err) {
    return {
      detector: null,
      error: err?.message || 'Local face detector could not be initialized.',
    };
  }
}
