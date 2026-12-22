import { Pressable, StyleSheet, Text, View } from 'react-native';

import { Segmented } from '@/components/Segmented';
import { t } from '@/lib/i18n';
import {
  ACCENTS,
  accentSwatch,
  colors,
  theme,
  themed,
  useAccent,
  useThemePreference,
  type ThemePreference,
} from '@/lib/theme';

/**
 * Görünüm (Sistem / Açık / Koyu) ve renk (yeşil, mavi, turuncu, mor) seçimi.
 * Geçmiş ekranındaki ayarlarda ve ilk açılış rehberinin son sayfasında.
 */
export function ThemePicker() {
  const preference = useThemePreference();
  const accent = useAccent();
  const options: { value: ThemePreference; label: string }[] = [
    { value: 'system', label: t.settings.system },
    { value: 'light', label: t.settings.light },
    { value: 'dark', label: t.settings.dark },
  ];

  return (
    <>
      <Segmented
        label={t.settings.appearance}
        options={options}
        value={preference}
        onChange={(v) => theme.setPreference(v)}
      />
      <View style={styles.row}>
        <Text style={styles.label}>{t.settings.color}</Text>
        <View style={styles.swatches} accessibilityRole="radiogroup" accessibilityLabel={t.settings.color}>
          {ACCENTS.map((a) => (
            <Pressable
              key={a}
              onPress={() => theme.setAccent(a)}
              hitSlop={4}
              style={[styles.ring, accent === a && { borderColor: accentSwatch(a) }]}
              accessibilityRole="radio"
              accessibilityState={{ checked: accent === a }}
              accessibilityLabel={t.settings.accents[a]}
            >
              <View style={[styles.swatch, { backgroundColor: accentSwatch(a) }]}>
                {accent === a && <Text style={styles.check}>✓</Text>}
              </View>
            </Pressable>
          ))}
        </View>
      </View>
    </>
  );
}

const styles = themed(() => StyleSheet.create({
  row: { flexDirection: 'row', alignItems: 'center' },
  label: { flex: 1, fontSize: 15, fontWeight: '600', color: colors.text },
  swatches: { flexDirection: 'row', gap: 8 },
  ring: { padding: 2, borderRadius: 20, borderWidth: 2, borderColor: 'transparent' },
  swatch: { width: 30, height: 30, borderRadius: 15, alignItems: 'center', justifyContent: 'center' },
  check: { color: '#fff', fontSize: 15, fontWeight: '700' },
}));
