import { useEffect, useRef, useState } from 'react';
import { api } from '../api/client';
import { formatDateTime } from '../utils/examUtils';

export default function InstructionsView({
  exam,
  existingAttempt,
  onBack,
  onAttemptReady,
  onResultReady,
}) {
  const [starting, setStarting] = useState(false);
  const [error, setError] = useState('');

  // Opt-in pre-exam camera check (only used when exam.requireCameraMonitoring is true)
  const [cameraStatus, setCameraStatus] = useState('idle'); // 'idle' | 'checking' | 'ready' | 'denied' | 'missing' | 'unavailable' | 'unsupported'
  const [cameraError, setCameraError] = useState('');
  const previewVideoRef = useRef(null);
  const previewStreamRef = useRef(null);

  function stopPreviewStream() {
    if (previewStreamRef.current) {
      for (const track of previewStreamRef.current.getTracks()) {
        track.stop();
      }
      previewStreamRef.current = null;
    }
  }

  useEffect(() => {
    return () => stopPreviewStream();
  }, []);

  async function handleCheckCamera() {
    setCameraError('');
    if (!navigator?.mediaDevices?.getUserMedia) {
      setCameraStatus('unsupported');
      setCameraError('Your browser does not support camera access (mediaDevices.getUserMedia).');
      return;
    }

    stopPreviewStream();
    setCameraStatus('checking');
    try {
      const stream = await navigator.mediaDevices.getUserMedia({
        video: { facingMode: 'user', width: { ideal: 320 }, height: { ideal: 240 } },
        audio: false,
      });
      previewStreamRef.current = stream;
      if (previewVideoRef.current) {
        previewVideoRef.current.srcObject = stream;
        previewVideoRef.current.play?.().catch(() => {});
      }
      const [track] = stream.getVideoTracks();
      if (!track || track.readyState !== 'live') {
        setCameraStatus('unavailable');
        setCameraError('Camera stream is not active.');
        return;
      }
      setCameraStatus('ready');
    } catch (err) {
      const name = err?.name || '';
      if (name === 'NotAllowedError' || name === 'PermissionDeniedError') {
        setCameraStatus('denied');
        setCameraError('Camera permission was denied. Allow camera access in browser settings and retry.');
      } else if (name === 'NotFoundError' || name === 'DevicesNotFoundError') {
        setCameraStatus('missing');
        setCameraError('No webcam device was detected.');
      } else {
        setCameraStatus('unavailable');
        setCameraError('Camera is temporarily unavailable or in use by another application.');
      }
    }
  }

  async function handleStartOrResume() {
    setError('');
    setStarting(true);
    stopPreviewStream();

    try {
      if (existingAttempt && existingAttempt.status === 'InProgress') {
        const freshAttempt = await api.getAttemptByExam(exam.id);
        if (freshAttempt.status !== 'InProgress') {
          const result = await api.getAttemptResult(freshAttempt.id);
          onResultReady(result);
          return;
        }
        onAttemptReady(freshAttempt);
        return;
      }

      const attempt = await api.startAttempt(exam.id);
      onAttemptReady(attempt);
    } catch (err) {
      if (err.status === 409) {
        try {
          const existing = await api.getAttemptByExam(exam.id);
          if (existing.status === 'InProgress') {
            onAttemptReady(existing);
            return;
          }
          const result = await api.getAttemptResult(existing.id);
          onResultReady(result);
          return;
        } catch {
          // Fall through to display the server error message
        }
      }
      setError(err.message || 'Unable to start the examination.');
    } finally {
      setStarting(false);
    }
  }

  return (
    <section className="page-container narrow" aria-labelledby="instructions-heading">
      <button
        type="button"
        className="btn btn-link"
        onClick={() => {
          stopPreviewStream();
          onBack();
        }}
        disabled={starting}
      >
        ← Back to Dashboard
      </button>

      <div className="card instructions-card">
        <div className="exam-card-top">
          <span className="subject-pill">{exam.subjectName}</span>
          <span className="status-pill status-info">Exam Instructions</span>
        </div>

        <h1 id="instructions-heading" className="instructions-title">
          {exam.title}
        </h1>

        <dl className="exam-meta instructions-meta">
          <div>
            <dt>Questions</dt>
            <dd>{exam.questionCount}</dd>
          </div>
          <div>
            <dt>Duration</dt>
            <dd>{exam.durationMinutes ? `${exam.durationMinutes} minutes` : 'Untimed'}</dd>
          </div>
          <div>
            <dt>Total Marks</dt>
            <dd>{exam.totalMarks}</dd>
          </div>
          <div>
            <dt>Passing Marks</dt>
            <dd>{exam.passingMarks}</dd>
          </div>
        </dl>

        <div className="exam-schedule">
          <div>
            <span className="meta-label">Scheduled Start:</span>{' '}
            <span>{exam.startsAtUtc ? formatDateTime(exam.startsAtUtc) : 'Available immediately'}</span>
          </div>
          <div>
            <span className="meta-label">Scheduled End:</span>{' '}
            <span>{exam.endsAtUtc ? formatDateTime(exam.endsAtUtc) : 'No fixed end time'}</span>
          </div>
        </div>

        <div className="rules-box">
          <h2>Important Rules</h2>
          <ul>
            <li>You are allowed a single attempt for this examination.</li>
            <li>
              Each question has four options (A, B, C, D). Unanswered questions receive zero marks.
            </li>
            <li>
              Your selected answers are autosaved to the server as you work.
            </li>
            <li>
              The countdown is governed by the server deadline (the earlier of your duration limit
              and the scheduled exam end time).
            </li>
            <li>
              If the deadline expires, your attempt is automatically submitted and evaluated.
            </li>
          </ul>
        </div>

        {exam.requireCameraMonitoring && (
          <div className="rules-box">
            <div className="exam-card-top" style={{ marginBottom: '0.5rem' }}>
              <h2 style={{ margin: 0 }}>Camera &amp; Presence Monitoring</h2>
              <span
                className={`status-pill ${
                  cameraStatus === 'ready'
                    ? 'status-success'
                    : cameraStatus === 'denied' || cameraStatus === 'missing' || cameraStatus === 'unavailable' || cameraStatus === 'unsupported'
                      ? 'status-warning'
                      : 'status-neutral'
                }`}
              >
                {cameraStatus === 'ready'
                  ? 'Camera Ready'
                  : cameraStatus === 'checking'
                    ? 'Checking...'
                    : cameraStatus === 'idle'
                      ? 'Not Checked'
                      : `Camera: ${cameraStatus}`}
              </span>
            </div>
            <p className="page-subtitle" style={{ marginBottom: '0.75rem' }}>
              This exam uses local webcam face-presence checks (zero, one, or multiple faces).
              Frames are processed strictly in your browser—no video or images are uploaded or stored.
            </p>

            <div className="camera-preview-row">
              <video
                ref={previewVideoRef}
                muted
                playsInline
                autoPlay
                className="camera-preview-box"
                aria-label="Pre-exam camera preview"
              />
              <div className="camera-preview-actions">
                <button
                  type="button"
                  className="btn btn-secondary btn-small"
                  onClick={handleCheckCamera}
                  disabled={cameraStatus === 'checking' || starting}
                >
                  {cameraStatus === 'ready'
                    ? 'Re-check Camera'
                    : cameraStatus === 'idle'
                      ? 'Check Camera'
                      : 'Retry Camera'}
                </button>
                {cameraError && (
                  <p className="text-warning" style={{ margin: 0, fontSize: '0.84rem' }}>
                    {cameraError}
                  </p>
                )}
              </div>
            </div>
          </div>
        )}

        {error && (
          <div className="alert alert-danger" role="alert">
            {error}
          </div>
        )}

        <div className="instructions-actions">
          <button
            type="button"
            className="btn btn-secondary"
            onClick={() => {
              stopPreviewStream();
              onBack();
            }}
            disabled={starting}
          >
            Cancel
          </button>
          <button
            type="button"
            className="btn btn-primary"
            onClick={handleStartOrResume}
            disabled={starting}
          >
            {starting
              ? 'Loading Examination...'
              : existingAttempt?.status === 'InProgress'
                ? 'Resume Examination'
                : 'Start Examination'}
          </button>
        </div>
      </div>
    </section>
  );
}
