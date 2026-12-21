/** A text and its selection, before or after a toolbar change. */
export interface TextSelection {
  readonly text: string;
  readonly start: number;
  readonly end: number;
}
