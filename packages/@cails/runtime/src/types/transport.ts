export interface TransportAdapter {
  readonly name: string;
  postMessage(json: string): void;
  onMessage(listener: (json: string) => void): () => void;
}
