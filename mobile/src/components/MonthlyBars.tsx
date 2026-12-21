import { useState } from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';

import type { MonthStats } from '@/lib/api';
import { formatDistance } from '@/lib/format';
import { colors, themed } from '@/lib/theme';

const MONTHS = ['Oca', 'Şub', 'Mar', 'Nis', 'May', 'Haz', 'Tem', 'Ağu', 'Eyl', 'Eki', 'Kas', 'Ara'];
const PLOT_HEIGHT = 84;
const BAR_WIDTH = 14; // ince çubuk; dokunma alanı ise sütunun tamamı

/**
 * Son aylarda yürünen mesafe. Tek seri olduğu için tek renk ve lejant yok.
 * Her sayıyı yazmak kalabalık yapar: sadece seçili ayın değeri yazılır (başta bu ay).
 * Bir sütuna dokununca o ayın değeri görünür.
 */
export function MonthlyBars({ months }: { months: MonthStats[] }) {
  const [selected, setSelected] = useState(months.length - 1);
  const max = Math.max(...months.map((m) => m.distanceMeters), 0);

  return (
    <View style={styles.plot}>
      {months.map((m, i) => {
        const height = max > 0 ? Math.round((m.distanceMeters / max) * PLOT_HEIGHT) : 0;
        const isSelected = i === selected;
        const label = `${MONTHS[m.month - 1]}: ${formatDistance(m.distanceMeters)}, ${m.trailCount} yürüyüş`;
        return (
          <Pressable
            key={`${m.year}-${m.month}`}
            style={styles.column}
            onPress={() => setSelected(i)}
            accessibilityRole="button"
            accessibilityLabel={label}
          >
            <View style={styles.barArea}>
              {isSelected && (
                <Text style={styles.value} numberOfLines={1}>
                  {m.distanceMeters > 0 ? formatDistance(m.distanceMeters) : '—'}
                </Text>
              )}
              {/* Değer 0 değilse en az 2 px: "çok az yürüdün" ile "hiç yürümedin" ayırt edilsin. */}
              {height > 0 || m.distanceMeters > 0 ? (
                <View style={[styles.bar, { height: Math.max(height, 2) }]} />
              ) : null}
            </View>
            <View style={styles.baseline} />
            <Text style={[styles.month, isSelected && styles.monthSelected]}>{MONTHS[m.month - 1]}</Text>
          </Pressable>
        );
      })}
    </View>
  );
}

const styles = themed(() => StyleSheet.create({
  plot: { flexDirection: 'row', alignItems: 'flex-end' },
  column: { flex: 1, alignItems: 'center' },
  barArea: { height: PLOT_HEIGHT + 20, justifyContent: 'flex-end', alignItems: 'center' },
  bar: {
    width: BAR_WIDTH,
    backgroundColor: colors.primary,
    borderTopLeftRadius: 4,
    borderTopRightRadius: 4,
  },
  value: { fontSize: 12, fontWeight: '700', color: colors.text, marginBottom: 4 },
  // Taban çizgisi silik: veri öne çıksın.
  baseline: { alignSelf: 'stretch', height: 1, backgroundColor: colors.border },
  month: { fontSize: 12, color: colors.muted, marginTop: 6 },
  monthSelected: { color: colors.text, fontWeight: '700' },
}));
