import { useState } from 'react';
import { StyleSheet, Text, View, type GestureResponderEvent, type LayoutChangeEvent } from 'react-native';
import Svg, { Circle, Line, Path } from 'react-native-svg';

import { pointAtDistance, type ElevationProfile, type ProfilePoint } from '@/features/trails/elevationProfile';
import { formatDistance } from '@/lib/format';
import { t } from '@/lib/i18n';
import { colors, themed } from '@/lib/theme';

const PLOT_HEIGHT = 80;
const PAD_TOP = 6; // çizgi ve nokta kenara yapışıp kesilmesin
/** Neredeyse düz rotada 5 m'lik fark dağ gibi görünmesin: dikey eksen en az bu kadar metreyi kapsar. */
const MIN_SPAN_M = 100;

const meters = (e: number) => `${Math.round(e)} m`;

/**
 * Rotanın yükseklik profili: yatayda mesafe, dikeyde irtifa.
 * Tek seri: tek renk, lejant yok. Sadece en yüksek ve en alçak değer yazılır.
 * Parmakla üzerinde gezinince o noktanın mesafesi ve irtifası üstte yazar, onScrub ile harita da işaretler.
 */
export function ElevationChart({
  profile,
  onScrub,
}: {
  profile: ElevationProfile;
  onScrub?: (point: ProfilePoint | null) => void;
}) {
  const [width, setWidth] = useState(0);
  const [selected, setSelected] = useState<ProfilePoint | null>(null);

  const { points, totalDistance, minElevation, maxElevation } = profile;
  const span = Math.max(maxElevation - minElevation, MIN_SPAN_M);
  const bottom = (minElevation + maxElevation) / 2 - span / 2;

  const x = (d: number) => (totalDistance > 0 ? (d / totalDistance) * width : 0);
  const y = (e: number) => PAD_TOP + (1 - (e - bottom) / span) * (PLOT_HEIGHT - PAD_TOP);

  // En fazla ~160 nokta: her çizimde yeniden hesaplamak ucuz.
  const line = points.map((p, i) => `${i === 0 ? 'M' : 'L'}${x(p.distance).toFixed(1)},${y(p.elevation).toFixed(1)}`).join('');
  const area = `${line}L${width},${PLOT_HEIGHT}L0,${PLOT_HEIGHT}Z`; // çizginin altını kapat

  function scrub(e: GestureResponderEvent) {
    if (width === 0) return;
    const ratio = Math.min(1, Math.max(0, e.nativeEvent.locationX / width));
    const point = pointAtDistance(points, ratio * totalDistance);
    setSelected(point);
    onScrub?.(point);
  }

  return (
    <View
      accessible
      accessibilityLabel={t.charts.elevationA11y(meters(minElevation), meters(maxElevation), formatDistance(totalDistance))}
    >
      {/* Üst satır: seçili nokta varsa onun değeri, yoksa irtifa aralığı. (Ok işareti kullanmıyoruz:
          "↑ 684 m" tırmanış gibi okunuyordu, oysa en yüksek nokta.) */}
      <View style={styles.header}>
        <Text style={styles.title}>{t.charts.elevationTitle}</Text>
        <Text style={styles.readout}>
          {selected
            ? `${formatDistance(selected.distance)} · ${meters(selected.elevation)}`
            : Math.round(minElevation) === Math.round(maxElevation)
              ? meters(maxElevation)
              : `${Math.round(minElevation)}–${meters(maxElevation)}`}
        </Text>
      </View>

      <View
        style={styles.plot}
        onLayout={(e: LayoutChangeEvent) => setWidth(e.nativeEvent.layout.width)}
        onStartShouldSetResponder={() => true}
        onMoveShouldSetResponder={() => true}
        onResponderTerminationRequest={() => false} // kaydırırken başka bileşen dokunuşu almasın
        onResponderGrant={scrub}
        onResponderMove={scrub}
      >
        {width > 0 && (
          <Svg width={width} height={PLOT_HEIGHT}>
            {/* Silik taban çizgisi: veri öne çıksın. */}
            <Line x1={0} y1={PLOT_HEIGHT - 0.5} x2={width} y2={PLOT_HEIGHT - 0.5} stroke={colors.border} strokeWidth={1} />
            <Path d={area} fill={colors.primary} fillOpacity={0.14} />
            <Path d={line} stroke={colors.primary} strokeWidth={2} fill="none" strokeLinejoin="round" strokeLinecap="round" />
            {selected && (
              <>
                <Line
                  x1={x(selected.distance)}
                  y1={0}
                  x2={x(selected.distance)}
                  y2={PLOT_HEIGHT}
                  stroke={colors.muted}
                  strokeWidth={1}
                />
                {/* Beyaz halka: nokta çizginin üstünde net görünsün. */}
                <Circle
                  cx={x(selected.distance)}
                  cy={y(selected.elevation)}
                  r={5}
                  fill={colors.primaryDark}
                  stroke={colors.card}
                  strokeWidth={2}
                />
              </>
            )}
          </Svg>
        )}
      </View>

      <View style={styles.axis}>
        <Text style={styles.axisText}>0</Text>
        <Text style={styles.axisText}>{formatDistance(totalDistance)}</Text>
      </View>
    </View>
  );
}

const styles = themed(() => StyleSheet.create({
  header: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'baseline', marginBottom: 4 },
  title: { fontSize: 12, color: colors.muted },
  readout: { fontSize: 13, fontWeight: '700', color: colors.text },
  plot: { height: PLOT_HEIGHT },
  axis: { flexDirection: 'row', justifyContent: 'space-between', marginTop: 2 },
  axisText: { fontSize: 11, color: colors.muted },
}));
