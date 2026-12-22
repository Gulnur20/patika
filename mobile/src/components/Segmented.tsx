import { Pressable, StyleSheet, Text, View } from 'react-native';

import { colors, themed } from '@/lib/theme';

/** Etiket + yan yana seçenekler ("Sistem | Açık | Koyu"). Biri seçili. */
export function Segmented<T extends string>(props: {
  label: string;
  options: { value: T; label: string }[];
  value: T;
  onChange: (value: T) => void;
}) {
  return (
    <View style={styles.row}>
      <Text style={styles.label}>{props.label}</Text>
      <View style={styles.segments} accessibilityRole="radiogroup" accessibilityLabel={props.label}>
        {props.options.map((o) => (
          <Pressable
            key={o.value}
            onPress={() => props.onChange(o.value)}
            style={[styles.segment, props.value === o.value && styles.segmentActive]}
            accessibilityRole="radio"
            accessibilityState={{ checked: props.value === o.value }}
          >
            <Text style={[styles.segmentText, props.value === o.value && styles.segmentTextActive]}>{o.label}</Text>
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
  segmentActive: { backgroundColor: colors.primary },
  segmentText: { fontSize: 14, color: colors.text },
  segmentTextActive: { color: colors.onPrimary, fontWeight: '700' },
}));
