export function formatDateTime(isoString) {
  if (!isoString) return 'Flexible / No fixed limit';
  const date = new Date(isoString);
  if (Number.isNaN(date.getTime())) return '—';
  return date.toLocaleString(undefined, {
    dateStyle: 'medium',
    timeStyle: 'short',
  });
}

export function formatCountdown(totalSeconds) {
  if (totalSeconds === null || totalSeconds === undefined) return 'Untimed';
  const clamped = Math.max(0, Math.floor(totalSeconds));
  const hours = Math.floor(clamped / 3600);
  const minutes = Math.floor((clamped % 3600) / 60);
  const seconds = clamped % 60;

  if (hours > 0) {
    return `${String(hours).padStart(2, '0')}:${String(minutes).padStart(2, '0')}:${String(seconds).padStart(2, '0')}`;
  }
  return `${String(minutes).padStart(2, '0')}:${String(seconds).padStart(2, '0')}`;
}

export function computePercentage(obtained, total) {
  if (!total || total <= 0) return 0;
  return Math.round((obtained / total) * 1000) / 10;
}

/**
 * Derives UI status for an assigned exam using server-provided results, active attempts, and server time.
 * The server remains authoritative when starting or resuming.
 */
export function getExamStatus(exam, resultByExamId, activeAttemptByExamId, serverNowMs) {
  const finalized = resultByExamId.get(exam.id);
  if (finalized) {
    return {
      key: 'completed',
      label: finalized.isPassed ? 'Completed · Passed' : 'Completed · Not Passed',
      tone: finalized.isPassed ? 'success' : 'warning',
    };
  }

  const activeAttempt = activeAttemptByExamId.get(exam.id);
  if (activeAttempt && activeAttempt.status === 'InProgress') {
    if (activeAttempt.deadlineUtc && serverNowMs >= new Date(activeAttempt.deadlineUtc).getTime()) {
      return { key: 'ended', label: 'Expired (Pending Sync)', tone: 'danger' };
    }
    return { key: 'in-progress', label: 'In Progress', tone: 'info' };
  }

  const startsAt = exam.startsAtUtc ? new Date(exam.startsAtUtc).getTime() : null;
  const endsAt = exam.endsAtUtc ? new Date(exam.endsAtUtc).getTime() : null;

  if (startsAt && serverNowMs < startsAt) {
    return { key: 'upcoming', label: 'Upcoming', tone: 'neutral' };
  }
  if (endsAt && serverNowMs >= endsAt) {
    return { key: 'ended', label: 'Ended', tone: 'danger' };
  }

  return { key: 'available', label: 'Available', tone: 'success' };
}
