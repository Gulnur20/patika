import { StyleSheet, View } from 'react-native';

import { colors, themed } from '@/lib/theme';

/** İnce ilerleme çubuğu (0–1). Başlanmışsa oran çok küçükken de bir iz görünür. */
export function ProgressBar({ ratio }: { ratio: number }) {
  const percent = ratio > 0 ? Math.min(100, Math.max(ratio * 100, 2)) : 0;
  return (
    <View style={styles.track}>
      <View style={[styles.fill, { width: `${percent}%` }]} />
    </View>
  );
}

const styles = themed(() =>
  StyleSheet.create({
    track: { height: 10, borderRadius: 5, backgroundColor: colors.border, overflow: 'hidden' },
    fill: { height: '100%', borderRadius: 5, backgroundColor: colors.primary },
  }),
);
