/** Yürüyüş sırasında kaydedilen tek bir GPS noktası. Backend'deki TrackPointDto ile aynı alanlar. */
export type TrackPoint = {
  latitude: number;
  longitude: number;
  elevation: number | null; // metre; telefon bazen vermez
  time: string; // ISO 8601, ör. 2026-12-15T10:00:05.000Z
  accuracy: number | null; // metre; küçük = iyi
};

export type RecordingStatus = 'idle' | 'recording' | 'finished';

export type RecordingState = {
  status: RecordingStatus;
  startedAt: string | null;
  finishedAt: string | null;
  points: TrackPoint[];
};
