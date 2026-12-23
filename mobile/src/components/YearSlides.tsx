import type { ReactNode } from 'react';
import { StyleSheet, Text, View } from 'react-native';
import Svg, { Circle, Defs, LinearGradient, Rect, Stop } from 'react-native-svg';

import { climbFact, compareYears, distanceFact, type ClimbFact, type DistanceFact } from '@/features/yearReview/yearFacts';
import type { YearReview } from '@/lib/api';
import { formatDecimal, formatDistance } from '@/lib/format';
import { t } from '@/lib/i18n';

// Yıllık özetin kaydırmalı kartları. Hepsi kare ve tema renginde; son kart paylaşılan resim.
// Yazılar telefonun yazı büyütme ayarından etkilenmez (allowFontScaling=false): kare kartın dışına taşmasın.
// Bütün ölçüler kartın boyuna oranla (u = kartın %1'i).

type SlideProps = { review: YearReview; size: number; colors: [string, string] };

function Square({ size, colors: [light, deep], children }: { size: number; colors: [string, string]; children: ReactNode }) {
  const u = size / 100;
  return (
    // Köşeler düz: paylaşılan resimde saydam köşe kalmasın (WhatsApp siyah gösteriyor).
    <View style={{ width: size, height: size, padding: 7 * u, overflow: 'hidden' }}>
      <Svg width={size} height={size} style={StyleSheet.absoluteFill}>
        <Defs>
          <LinearGradient id="bg" x1="0" y1="0" x2="1" y2="1">
            <Stop offset="0" stopColor={light} />
            <Stop offset="1" stopColor={deep} />
          </LinearGradient>
        </Defs>
        <Rect width={size} height={size} fill="url(#bg)" />
        {[30, 48, 66].map((r) => (
          <Circle key={r} cx={size * 0.92} cy={size * 0.1} r={r * u} stroke="#fff" strokeOpacity={0.07} strokeWidth={0.5 * u} fill="none" />
        ))}
      </Svg>
      {children}
    </View>
  );
}

/** Kartın içindeki yazı: boyu kartın yüzdesi olarak. */
function T({ size, u, style, lines, children }: { size: number; u: number; style?: object; lines?: number; children: ReactNode }) {
  return (
    <Text allowFontScaling={false} numberOfLines={lines} style={[styles.text, { fontSize: size * u }, style]}>
      {children}
    </Text>
  );
}

/** Başlık + kocaman sayı + altında bir iki satır: çoğu kart bu kalıpta. */
function BigNumber({ size, colors, label, value, notes }: { size: number; colors: [string, string]; label: string; value: string; notes: string[] }) {
  const u = size / 100;
  return (
    <Square size={size} colors={colors}>
      <T size={4} u={u} style={styles.brand}>PATİKA</T>
      <View style={styles.middle}>
        <T size={5} u={u} style={styles.soft}>{label}</T>
        <T size={17} u={u} style={styles.big} lines={1}>{value}</T>
        {notes.map((n) => (
          <T key={n} size={4.6} u={u} style={[styles.note, { marginTop: 2 * u }]}>{n}</T>
        ))}
      </View>
    </Square>
  );
}

const times = (x: number) => formatDecimal(x, Number.isInteger(x) ? 0 : 1);

function distanceText(f: DistanceFact | null) {
  return f ? t.yearReview.facts[f.kind](times(f.times)) : null;
}

function climbText(f: ClimbFact | null) {
  return f ? t.yearReview.facts[f.kind](times(f.times)) : null;
}

function changeText(review: YearReview) {
  const c = compareYears(review.totals.distanceMeters, review.previousYear.distanceMeters);
  return c.kind === 'first' || c.kind === 'same' ? t.yearReview.change[c.kind] : t.yearReview.change[c.kind](formatDistance(c.meters));
}

const hours = (seconds: number) => formatDecimal(seconds / 3600, seconds >= 36_000 ? 0 : 1);

export function IntroSlide({ review, size, colors }: SlideProps) {
  return (
    <BigNumber
      size={size}
      colors={colors}
      label={t.yearReview.intro}
      value={String(review.year)}
      notes={[t.yearReview.introStats(review.totals.trailCount, review.activeDays), t.yearReview.swipe]}
    />
  );
}

export function DistanceSlide({ review, size, colors }: SlideProps) {
  const fact = distanceText(distanceFact(review.totals.distanceMeters));
  return (
    <BigNumber
      size={size}
      colors={colors}
      label={t.yearReview.distanceTitle}
      value={formatDistance(review.totals.distanceMeters)}
      notes={[...(fact ? [fact] : []), changeText(review)]}
    />
  );
}

export function ClimbSlide({ review, size, colors }: SlideProps) {
  const gain = review.totals.elevationGainMeters;
  const fact = climbText(climbFact(gain));
  return (
    <BigNumber
      size={size}
      colors={colors}
      label={t.yearReview.climbTitle}
      value={gain > 0 ? `${Math.round(gain)} m` : '—'}
      notes={gain > 0 && fact ? [fact] : [t.yearReview.noClimb]}
    />
  );
}

export function TimeSlide({ review, size, colors }: SlideProps) {
  const notes = [
    ...(review.longestStreakDays >= 2 ? [t.yearReview.streak(review.longestStreakDays)] : []),
    ...(review.favoriteWeekday != null ? [t.yearReview.favoriteDay(t.yearReview.weekdays[review.favoriteWeekday])] : []),
  ];
  const seconds = review.totals.durationSeconds;
  return seconds > 0 ? (
    <BigNumber
      size={size}
      colors={colors}
      label={t.yearReview.timeTitle}
      value={t.yearReview.hours(hours(seconds))}
      notes={[t.yearReview.days(review.activeDays), ...notes]}
    />
  ) : (
    <BigNumber size={size} colors={colors} label={t.yearReview.daysTitle} value={String(review.activeDays)} notes={notes} />
  );
}

export function MonthsSlide({ review, size, colors }: SlideProps) {
  const u = size / 100;
  const max = Math.max(...review.months.map((m) => m.distanceMeters), 1);
  const busiest = review.busiestMonth ? review.months[review.busiestMonth - 1] : null;
  const plot = 42 * u;
  return (
    <Square size={size} colors={colors}>
      <T size={4} u={u} style={styles.brand}>PATİKA</T>
      <T size={5} u={u} style={[styles.soft, { marginTop: 6 * u }]}>{t.yearReview.monthsTitle}</T>
      <View style={[styles.bars, { height: plot, marginTop: 4 * u }]}>
        {review.months.map((m) => {
          const h = m.distanceMeters > 0 ? Math.max((m.distanceMeters / max) * plot, 1.2 * u) : 0.6 * u;
          const top = m.month === review.busiestMonth;
          return (
            <View key={m.month} style={styles.barColumn}>
              <View style={{ width: 4 * u, height: h, borderRadius: u, backgroundColor: '#fff', opacity: top ? 1 : 0.55 }} />
            </View>
          );
        })}
      </View>
      <View style={[styles.bars, { marginTop: 1.5 * u }]}>
        {t.charts.months.map((name) => (
          <View key={name} style={styles.barColumn}>
            <T size={2.6} u={u} style={styles.soft} lines={1}>{name.slice(0, 1)}</T>
          </View>
        ))}
      </View>
      {busiest && (
        <T size={4.6} u={u} style={[styles.note, { marginTop: 'auto' }]}>
          {t.yearReview.busiestMonth(t.yearReview.monthNames[busiest.month - 1], formatDistance(busiest.distanceMeters))}
        </T>
      )}
    </Square>
  );
}

export function HighlightsSlide({ review, size, colors }: SlideProps) {
  const u = size / 100;
  const items = [
    review.longest && { label: t.yearReview.longest, title: review.longest.title, value: formatDistance(review.longest.distanceMeters) },
    review.highestClimb && {
      label: t.yearReview.highestClimb,
      title: review.highestClimb.title,
      value: `${Math.round(review.highestClimb.elevationGainMeters)} m`,
    },
  ].filter((x): x is { label: string; title: string; value: string } => !!x);
  return (
    <Square size={size} colors={colors}>
      <T size={4} u={u} style={styles.brand}>PATİKA</T>
      <T size={5} u={u} style={[styles.soft, { marginTop: 6 * u }]}>{t.yearReview.highlightsTitle}</T>
      <View style={[styles.middle, { gap: 6 * u }]}>
        {items.map((i) => (
          <View key={i.label}>
            <T size={3.8} u={u} style={styles.soft}>{i.label}</T>
            <T size={6.4} u={u} style={styles.title} lines={2}>{i.title}</T>
            <T size={5} u={u} style={styles.note}>{i.value}</T>
          </View>
        ))}
      </View>
    </Square>
  );
}

/** Son kart, paylaşılan resim: bütün yılın beş sayısı. */
export function SummarySlide({ review, size, colors }: SlideProps) {
  const u = size / 100;
  const { totals } = review;
  const stats = [
    { label: t.yearReview.distance, value: formatDistance(totals.distanceMeters) },
    { label: t.yearReview.walks, value: String(totals.trailCount) },
    ...(totals.elevationGainMeters > 0 ? [{ label: t.yearReview.climb, value: `${Math.round(totals.elevationGainMeters)} m` }] : []),
    ...(totals.durationSeconds > 0 ? [{ label: t.yearReview.time, value: t.yearReview.hours(hours(totals.durationSeconds)) }] : []),
    { label: t.yearReview.activeDays, value: String(review.activeDays) },
  ];
  return (
    <Square size={size} colors={colors}>
      <T size={4} u={u} style={styles.brand}>PATİKA</T>
      <T size={7} u={u} style={[styles.title, { marginTop: 4 * u }]} lines={2}>{t.yearReview.summaryTitle(review.year)}</T>
      <View style={[styles.grid, { marginTop: 'auto', rowGap: 5 * u }]}>
        {stats.map((s) => (
          <View key={s.label} style={styles.cell}>
            <T size={7} u={u} style={styles.value} lines={1}>{s.value}</T>
            <T size={3.4} u={u} style={styles.soft}>{s.label}</T>
          </View>
        ))}
      </View>
      <T size={3} u={u} style={[styles.soft, { marginTop: 5 * u }]}>🥾 {t.yearReview.footer}</T>
    </Square>
  );
}

const styles = StyleSheet.create({
  text: { color: '#fff' },
  brand: { fontWeight: '800', letterSpacing: 3, opacity: 0.9 },
  soft: { opacity: 0.8 },
  note: { fontWeight: '600' },
  big: { fontWeight: '800', fontVariant: ['tabular-nums'] },
  title: { fontWeight: '800' },
  value: { fontWeight: '800', fontVariant: ['tabular-nums'] },
  middle: { flex: 1, justifyContent: 'center' },
  bars: { flexDirection: 'row', alignItems: 'flex-end' },
  barColumn: { flex: 1, alignItems: 'center' },
  grid: { flexDirection: 'row', flexWrap: 'wrap' },
  cell: { width: '50%' },
});
