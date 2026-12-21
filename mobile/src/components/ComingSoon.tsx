import { StyleSheet, Text, View } from 'react-native';

import { colors, themed } from '@/lib/theme';

/** Henüz yapılmamış ekranlar için geçici içerik. */
export function ComingSoon({ emoji, title, text }: { emoji: string; title: string; text: string }) {
  return (
    <View style={styles.container}>
      <Text style={styles.emoji}>{emoji}</Text>
      <Text style={styles.title}>{title}</Text>
      <Text style={styles.text}>{text}</Text>
    </View>
  );
}

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, alignItems: 'center', justifyContent: 'center', padding: 32, backgroundColor: colors.background },
  emoji: { fontSize: 56 },
  title: { fontSize: 20, fontWeight: '700', color: colors.text, marginTop: 12 },
  text: { fontSize: 15, color: colors.muted, marginTop: 8, textAlign: 'center', lineHeight: 22 },
}));
