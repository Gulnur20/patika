import { Pressable, Text, View } from 'react-native';

import { i18n, t, useLanguagePreference, type LanguagePreference } from '@/lib/i18n';
import { theme, useThemePreference, type ThemePreference } from '@/lib/theme';

import { styles } from './styles';

// Görünüm ve dil ayarları.

/** Görünüm ve dil: telefonun ayarına uy ya da elle seç. */
export function SettingsCard() {
  const themePreference = useThemePreference();
  const languagePreference = useLanguagePreference();
  const themeOptions: { value: ThemePreference; label: string }[] = [
    { value: 'system', label: t.settings.system },
    { value: 'light', label: t.settings.light },
    { value: 'dark', label: t.settings.dark },
  ];
  // Dil adları her dilde kendi dilinde yazılır: İngilizce görünen biri "Türkçe"yi yine bulabilsin.
  const languageOptions: { value: LanguagePreference; label: string }[] = [
    { value: 'system', label: t.settings.system },
    { value: 'tr', label: 'Türkçe' },
    { value: 'en', label: 'English' },
  ];
  return (
    <View style={[styles.card, styles.settings]}>
      <Segmented
        label={t.settings.appearance}
        options={themeOptions}
        value={themePreference}
        onChange={(v) => theme.setPreference(v)}
      />
      <Segmented
        label={t.settings.language}
        options={languageOptions}
        value={languagePreference}
        onChange={(v) => i18n.setPreference(v)}
      />
    </View>
  );
}

export function Segmented<T extends string>(props: {
  label: string;
  options: { value: T; label: string }[];
  value: T;
  onChange: (value: T) => void;
}) {
  return (
    <View style={styles.themeRow}>
      <Text style={[styles.flex, styles.themeLabel]}>{props.label}</Text>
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
