declare class JitsiMeetExternalAPI {

  constructor(
    domain: string,
    options: {
      roomName: string;
      width?: string | number;
      height?: string | number;
      parentNode?: HTMLElement;

      userInfo?: {
        displayName?: string;
        email?: string;
      };

      configOverwrite?: Record<string, unknown>;

      interfaceConfigOverwrite?: Record<string, unknown>;
    }
  );

  dispose(): void;

  executeCommand(
    command: string,
    ...args: unknown[]
  ): void;

  addEventListener(
    event: string,
    listener: (event?: unknown) => void
  ): void;
}