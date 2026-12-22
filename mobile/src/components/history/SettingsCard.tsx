import { View } from 'react-native';

import { Segmented } from '@/components/Segmented';
import { ThemePicker } from '@/components/ThemePicker';
import { i18n, t, useLanguagePreference, type LanguagePreference } from '@/lib/i18n';

import { styles } from './styles';

/** Görünüm, renk ve dil: telefonun ayarına uy ya da elle seç. */
export function SettingsCard() {
  const languagePreference = useLanguagePreference();
  // Dil adları her dilde kendi dilinde yazılır: İngilizce görünen biri "Türkçe"yi yine bulabilsin.
  const languageOptions: { value: LanguagePreference; label: string }[] = [
    { value: 'system', label: t.settings.system },
    { value: 'tr', label: 'Türkçe' },
    { value: 'en', label: 'English' },
  ];
  return (
    <View style={[styles.card, styles.settings]}>
      <ThemePicker />
      <Segmented
        label={t.settings.language}
        options={languageOptions}
        value={languagePreference}
        onChange={(v) => i18n.setPreference(v)}
      />
    </View>
  );
}
