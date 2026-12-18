export interface CommitSource {
  readonly requireCommit: boolean;
  readonly sourceCommit?: string;
}

export function versionFrom(buildProps: string, commit: string | null): string;
export function commitFrom(read: (path: string) => string | null): string | null;
export function buildCommit(
  read: ((path: string) => string | null) | null,
  source: CommitSource,
): string | null;
export function gitDirectoryPointer(text: string): string | null;
export function appVersionDefine(options: { readonly requireCommit: boolean }): {
  __APP_VERSION__: string;
};
