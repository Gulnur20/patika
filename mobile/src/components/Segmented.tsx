import { Pressable, StyleSheet, Text, View } from 'react-native';

import { colors, themed } from '@/lib/theme';

/**
 * Etiket + yan yana seçenekler ("Sistem | Açık | Koyu"). Biri seçili.
 * Etiket verilmezse sekme gibi boydan boya uzanır (her seçenek eşit genişlikte); o zaman a11yLabel verin.
 */
export function Segmented<T extends string>(props: {
  label?: string;
  a11yLabel?: string;
  options: { value: T; label: string }[];
  value: T;
  onChange: (value: T) => void;
}) {
  return (
    <View style={styles.row}>
      {props.label != null && <Text style={styles.label}>{props.label}</Text>}
      <View
        style={[styles.segments, props.label == null && styles.fill]}
        accessibilityRole="radiogroup"
        accessibilityLabel={props.label ?? props.a11yLabel}
      >
        {props.options.map((o) => (
          <Pressable
            key={o.value}
            onPress={() => props.onChange(o.value)}
            style={[styles.segment, props.label == null && styles.fillSegment, props.value === o.value && styles.segmentActive]}
            accessibilityRole="radio"
            accessibilityState={{ checked: props.value === o.value }}
          >
            <Text
              style={[styles.segmentText, props.value === o.value && styles.segmentTextActive]}
              numberOfLines={1}
            >
              {o.label}
            </Text>
          </Pressable>
        ))}
      </View>
    </View>
  );
}

const styles = themed(() => StyleSheet.create({
  row: { flexDirection: 'row', alignItems: 'center' },
  label: { flex: 1, fontSize: 15, fontWeight: '600', color: colors.text },
  segments: { flexDirection: 'row', borderRadius: 18, borderWidth: 1, borderColor: colors.border, overflow: 'hidden' },
  segment: { paddingHorizontal: 12, paddingVertical: 7 },
  fill: { flex: 1 },
  fillSegment: { flex: 1, alignItems: 'center', paddingHorizontal: 4 },
  segmentActive: { backgroundColor: colors.primary },
  segmentText: { fontSize: 14, color: colors.text },
  segmentTextActive: { color: colors.onPrimary, fontWeight: '700' },
}));
