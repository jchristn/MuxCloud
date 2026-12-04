import { Pressable } from 'react-native';
import { useTheme } from '@/theme/ThemeContext';
import { radius, spacing } from '@/theme/palette';
import { T } from '../ui';

/** A small pill button in the conversation header (Undo, Redo, Stats, Instructions). */
export function HeaderAction({ label, onPress, enabled = true }: { label: string; onPress: () => void; enabled?: boolean }) {
  const p = useTheme();
  return (
    <Pressable
      onPress={onPress}
      disabled={!enabled}
      accessibilityRole="button"
      accessibilityState={{ disabled: !enabled }}
      hitSlop={6}
      style={{
        minHeight: 30,
        paddingHorizontal: spacing.md,
        justifyContent: 'center',
        borderRadius: radius.pill,
        borderWidth: 1,
        borderColor: p.line,
        opacity: enabled ? 1 : 0.45,
      }}
    >
      <T variant="small" style={{ color: p.text, fontWeight: '600' }}>
        {label}
      </T>
    </Pressable>
  );
}
