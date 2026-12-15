export const MONITORING_CONFIG = {
  // Browser event cooldown & offline retry
  CLIENT_COOLDOWN_MS: 3000,
  RETRY_FLUSH_INTERVAL_MS: 5000,
  MAX_QUEUED_EVENTS: 25,

  // Local webcam & face-presence detection (no raw video uploaded)
  FACE_SAMPLE_INTERVAL_MS: 1500,
  FACE_ABSENT_GRACE_MS: 6000,
  MULTIPLE_FACES_CONSECUTIVE_THRESHOLD: 2,
  FACE_EVENT_COOLDOWN_MS: 15000,

  // MediaPipe Face Detector assets
  MEDIAPIPE_WASM_ROOT: 'https://cdn.jsdelivr.net/npm/@mediapipe/tasks-vision@latest/wasm',
  MEDIAPIPE_FACE_MODEL_URL:
    'https://storage.googleapis.com/mediapipe-models/face_detector/blaze_face_short_range/float16/1/blaze_face_short_range.tflite',
};
