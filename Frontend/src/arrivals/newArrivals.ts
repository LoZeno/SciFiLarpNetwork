/** How many of one kind came in and are still unread, and what starts the count again at 0. */
export interface NewArrivals {
  readonly count: number;
  readonly reset: () => void;
}
