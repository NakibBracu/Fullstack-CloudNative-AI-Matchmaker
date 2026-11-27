import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AccountService } from '../../../core/services/account-service';

interface ProfileLink {
  label: string;
  url: string;
}

interface SkillGroup {
  title: string;
  items: string[];
}

@Component({
  selector: 'app-about-developer',
  imports: [RouterLink],
  templateUrl: './about-developer.html',
  styleUrl: './about-developer.css',
})
export class AboutDeveloper {
  private readonly portfolioUrl = 'https://nakib-portfolio.netlify.app';

  protected readonly name = 'Md. Nakib Rahaman';
  protected readonly initials = 'NR';
  protected readonly photoUrl = `${this.portfolioUrl}/assets/profile.jpg`;
  protected readonly cvUrl = `${this.portfolioUrl}/assets/Md_Nakib_Rahaman_CV.pdf`;

  private accountService = inject(AccountService);

  /** Logged-in members go straight to AI matches; visitors go home, where Register is. */
  protected readonly isLoggedIn = computed(() => !!this.accountService.currentUser());

  /** Falls back to the initials avatar if the hosted photo can't load. */
  protected readonly photoFailed = signal(false);

  protected readonly portfolioLink = `${this.portfolioUrl}/#/`;

  protected readonly links: ProfileLink[] = [
    { label: 'GitHub', url: 'https://github.com/NakibBracu' },
    { label: 'LinkedIn', url: 'https://www.linkedin.com/in/md-nakib-rahaman-69246a132/' },
    { label: 'Medium', url: 'https://medium.com/@nakib.rahaman26' },
    { label: 'Google Scholar', url: 'https://scholar.google.com/citations?hl=en&user=PWa_P7EAAAAJ' },
  ];

  protected readonly email = 'nakib.rahaman26@gmail.com';

  protected readonly playlistUrl = 'https://www.youtube.com/playlist?list=PLIj4d-5UFACk';

  protected readonly projectHighlights: string[] = [
    'ASP.NET Core 10 API and Angular 20 SPA, running in production',
    'AI matchmaking: Google Gemini embeddings in Qdrant, ranked by cosine similarity plus hard filters',
    'Real-time chat, read receipts and online presence over SignalR with a Redis backplane',
    'Self-hosted Jitsi video calls secured with JWT',
    'SSLCommerz subscriptions with idempotent webhooks, a MassTransit + RabbitMQ outbox, QuestPDF vouchers and refunds',
    'Security: rotating refresh tokens, Google sign-in, MFA, OTP, reCAPTCHA and a Bloom filter email check',
    'Rate limiting on login, registration and OTP; Idempotency-Key handling on important POST requests',
    'OpenTelemetry, Prometheus, Loki, Jaeger and Grafana; Hangfire jobs and automated database backups',
    'Dockerized behind Nginx on a Linux VPS, deployed with GitHub Actions',
  ];

  protected readonly skills: SkillGroup[] = [
    {
      title: 'Backend & APIs',
      items: ['C#', '.NET Core / ASP.NET MVC', 'REST API', 'Worker Services', 'SignalR', 'Hangfire',
        'JWT, OAuth, MFA', 'Role / Policy / Claim AuthZ', 'SSLCommerz', 'Jitsi (JWT)'],
    },
    {
      title: 'Data & Persistence',
      items: ['SQL Server', 'Entity Framework Core', 'ADO.NET', 'SQLite', 'MySQL', 'Supabase',
        'Redis (Caching, Pub/Sub, Backplane)', 'Qdrant (Vector DB)'],
    },
    {
      title: 'AI & Messaging',
      items: ['Google Gemini (Embeddings)', 'Vector Search (Cosine Similarity)', 'RabbitMQ', 'MassTransit'],
    },
    {
      title: 'Architecture & Patterns',
      items: ['Clean Architecture', 'Dependency Injection', 'OOP & SOLID', 'Repository & Unit of Work',
        'Builder, Factory, Singleton, Prototype', 'Event-Driven, Outbox Pattern', 'Idempotency, Rate Limiting'],
    },
    {
      title: 'Testing & Observability',
      items: ['NUnit', 'xUnit', 'Serilog', 'OpenTelemetry', 'Prometheus', 'Grafana', 'Loki', 'Jaeger'],
    },
    {
      title: 'Frontend',
      items: ['Angular (Signals, Standalone)', 'TypeScript', 'JavaScript', 'jQuery, AJAX', 'Razor', 'Tailwind CSS, DaisyUI'],
    },
    {
      title: 'DevOps & Tools',
      items: ['Docker, Docker Compose', 'Nginx (Reverse Proxy, TLS)', 'Linux VPS', 'Kubernetes (K3s)',
        'GitHub Actions', 'Git', 'n8n', 'MailKit'],
    },
    {
      title: 'Cloud (AWS)',
      items: ['EC2', 'IAM', 'S3', 'SQS', 'DynamoDB', 'Terraform', 'Pulumi'],
    },
  ];
}
