/** Answers a fake server carries out at once but sends only when the test lets them go, as a slow network does. */
export class HeldAnswers {
  private readonly gates = new Map<string, Promise<void>[]>();

  /** Holds the answer to the next request named `request`, until the returned function is called. */
  hold(request: string): () => void {
    let release = () => undefined as void;
    const gate = new Promise<void>((resolve) => {
      release = resolve;
    });
    this.gates.set(request, [...(this.gates.get(request) ?? []), gate]);
    return () => release();
  }

  /** `response` as it is, or once its hold is released when the request named `request` is held. */
  answer(request: string, response: Response): Response | Promise<Response> {
    const gate = this.gates.get(request)?.shift();
    return gate === undefined ? response : gate.then(() => response);
  }
}
