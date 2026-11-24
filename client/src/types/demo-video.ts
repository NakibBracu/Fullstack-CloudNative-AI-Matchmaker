export type DemoVideo = {
  id: number;
  title: string;
  description?: string | null;
  youTubeVideoId: string;
  displayOrder: number;
  isPublished: boolean;
  createdAt: string;
};

export type UpsertDemoVideo = {
  title: string;
  description?: string | null;
  /** Any YouTube link (watch / youtu.be / embed / shorts) or a bare 11-char id. */
  youTubeUrl: string;
  displayOrder: number;
  isPublished: boolean;
};
