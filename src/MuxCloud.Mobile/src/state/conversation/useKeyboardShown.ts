import { useEffect, useState, type RefObject } from 'react';
import { Keyboard, Platform, type ScrollViewInstance } from 'react-native';

/** Whether the keyboard is up; keeps the latest reply in view above the composer as it rises. */
export function useKeyboardShown(scroll: RefObject<ScrollViewInstance | null>): boolean {
  const [shown, setShown] = useState(false);
  useEffect(() => {
    const show = Keyboard.addListener(Platform.OS === 'ios' ? 'keyboardWillShow' : 'keyboardDidShow', () => {
      setShown(true);
      setTimeout(() => scroll.current?.scrollToEnd({ animated: true }), 120);
    });
    const hide = Keyboard.addListener(Platform.OS === 'ios' ? 'keyboardWillHide' : 'keyboardDidHide', () => setShown(false));
    return () => {
      show.remove();
      hide.remove();
    };
  }, [scroll]);
  return shown;
}
