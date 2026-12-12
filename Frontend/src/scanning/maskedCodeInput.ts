export type MaskedCodeInputProps =
  { readonly type: 'text'; readonly className: 'masked-code' } | { readonly type: 'password' };

/**
 * The type and class of a field for a secret code typed on a shared terminal. Browsers offer to save only password
 * fields, so where the browser can draw a text field as dots (`-webkit-text-security`), the field is text; elsewhere it
 * stays a password field, so the code is never shown in clear.
 */
export function maskedCodeInputProps(): MaskedCodeInputProps {
  const css = (globalThis as { CSS?: { supports?: (property: string, value: string) => boolean } })
    .CSS;
  return css?.supports?.('-webkit-text-security', 'disc') === true
    ? { type: 'text', className: 'masked-code' }
    : { type: 'password' };
}
