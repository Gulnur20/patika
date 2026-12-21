import { useEffect, useState } from 'react';
import {
  ActivityIndicator,
  Pressable,
  StyleSheet,
  Text,
  TextInput,
  View,
  type TextInputProps,
} from 'react-native';

import { colors, themed } from '@/lib/theme';

/** Etiketli metin kutusu; altında sunucudan gelen alan hataları (ör. "Şifre en az 8 karakter olmalı."). */
export function Field({ label, errors, style, ...input }: TextInputProps & { label: string; errors?: string[] }) {
  return (
    <View style={styles.field}>
      <Text style={styles.label}>{label}</Text>
      <TextInput
        placeholderTextColor={colors.muted}
        autoCapitalize="none"
        autoCorrect={false}
        {...input}
        style={[styles.input, errors && styles.inputError, style]}
      />
      {errors?.map((e) => (
        <Text key={e} style={styles.error}>
          {e}
        </Text>
      ))}
    </View>
  );
}

/** Büyük, yuvarlak ana düğme; çalışırken dönen simge gösterir. */
export function PrimaryButton(props: { title: string; onPress: () => void; disabled?: boolean; busy?: boolean }) {
  const inactive = props.disabled || props.busy;
  return (
    <Pressable
      onPress={props.onPress}
      disabled={inactive}
      accessibilityRole="button"
      style={({ pressed }) => [styles.button, { opacity: inactive ? 0.5 : pressed ? 0.85 : 1 }]}
    >
      {props.busy ? <ActivityIndicator color="#fff" /> : <Text style={styles.buttonText}>{props.title}</Text>}
    </Pressable>
  );
}

/** Formun altındaki genel hata mesajı. */
export function FormError({ message }: { message: string | null }) {
  return message ? <Text style={styles.error}>{message}</Text> : null;
}

/**
 * "Kodu tekrar gönder" için geri sayım: start(60) deyince 60'tan 0'a iner.
 * Sunucu da aynı kuralı uyguluyor (dakikada bir kod); bu sadece düğmeyi boşuna basılmaz yapar.
 */
export function useCountdown() {
  const [until, setUntil] = useState(0);
  const [now, setNow] = useState(() => Date.now());

  useEffect(() => {
    if (until <= now) return;
    const timer = setInterval(() => setNow(Date.now()), 1000);
    return () => clearInterval(timer);
  }, [until, now]);

  return {
    secondsLeft: Math.max(0, Math.ceil((until - now) / 1000)),
    start(seconds: number) {
      const t = Date.now();
      setNow(t);
      setUntil(t + seconds * 1000);
    },
  };
}

export const RESEND_SECONDS = 60;

/** Kod kutusu için ortak ayarlar: sadece rakam, en fazla 6 hane, telefon kodu otomatik önerebilsin. */
export const codeInputProps: TextInputProps = {
  keyboardType: 'number-pad',
  maxLength: 6,
  autoComplete: 'one-time-code',
  textContentType: 'oneTimeCode',
};

const styles = themed(() => StyleSheet.create({
  field: { gap: 6 },
  label: { fontSize: 14, fontWeight: '600', color: colors.text },
  input: {
    borderWidth: 1,
    borderColor: colors.border,
    backgroundColor: colors.card,
    borderRadius: 10,
    paddingHorizontal: 12,
    paddingVertical: 12,
    fontSize: 16,
    color: colors.text,
  },
  inputError: { borderColor: colors.danger },
  error: { fontSize: 13, color: colors.danger },
  button: {
    height: 54,
    borderRadius: 27,
    backgroundColor: colors.primary,
    alignItems: 'center',
    justifyContent: 'center',
    marginTop: 8,
  },
  buttonText: { color: '#fff', fontSize: 18, fontWeight: '700' },
}));
