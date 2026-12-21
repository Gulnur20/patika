import { Pressable, StyleSheet, Text, View } from 'react-native';

import { colors, themed } from '@/lib/theme';

type Props = {
  /** 0-5; kesirli olabilir (ortalama): 4,3 → 4 dolu yıldız. */
  value: number;
  size?: number;
  /** Verilirse yıldızlara dokunarak puan seçilir (yorum formu). */
  onChange?: (rating: number) => void;
};

/** ★★★★☆. Ortalama yarım yıldıza değil, en yakın tam yıldıza yuvarlanır; yanında sayı zaten yazıyor. */
export function Stars({ value, size = 16, onChange }: Props) {
  const filled = Math.round(value);
  return (
    <View style={styles.row} accessibilityLabel={`5 üzerinden ${value.toString().replace('.', ',')} yıldız`}>
      {[1, 2, 3, 4, 5].map((n) => {
        const star = (
          <Text style={[{ fontSize: size, lineHeight: size * 1.2 }, n <= filled ? styles.on : styles.off]}>
            {n <= filled ? '★' : '☆'}
          </Text>
        );
        return onChange ? (
          <Pressable
            key={n}
            onPress={() => onChange(n)}
            hitSlop={6}
            style={styles.touch}
            accessibilityRole="button"
            accessibilityLabel={`${n} yıldız`}
            accessibilityState={{ selected: n === value }}
          >
            {star}
          </Pressable>
        ) : (
          <View key={n}>{star}</View>
        );
      })}
    </View>
  );
}

const styles = themed(() => StyleSheet.create({
  row: { flexDirection: 'row', alignItems: 'center' },
  touch: { paddingHorizontal: 4 },
  on: { color: colors.warning },
  off: { color: colors.muted },
}));
