using EsignatureDemo.Models;

using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EsignatureDemo.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<Template> Templates => Set<Template>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<Submitter> Submitters => Set<Submitter>();
    public DbSet<Attendee> Attendees => Set<Attendee>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<EventKind>().HaveConversion<string>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Attendee>()
            .HasOne(attendee => attendee.Submitter)
            .WithOne(submitter => submitter.Attendee)
            .HasForeignKey<Attendee>(attendee => attendee.SubmitterId);

        modelBuilder.Entity<Document>()
            .HasOne(document => document.Submission)
            .WithOne()
            .HasForeignKey<Document>(document => document.SubmissionId);

        modelBuilder.Entity<Document>()
            .HasOne(document => document.Attendee)
            .WithOne(attendee => attendee.Document)
            .HasForeignKey<Document>(document => document.AttendeeId);

        modelBuilder.Entity<Template>()
            .HasMany(template => template.Events)
            .WithOne(@event => @event.Template)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<Account>().Property(account => account.CreatedAt).HasDefaultValueSql("now()");
        modelBuilder.Entity<Event>().Property(@event => @event.CreatedAt).HasDefaultValueSql("now()");
        modelBuilder.Entity<Template>().Property(template => template.CreatedAt).HasDefaultValueSql("now()");
        modelBuilder.Entity<Submission>().Property(submission => submission.CreatedAt).HasDefaultValueSql("now()");
        modelBuilder.Entity<Submitter>().Property(submitter => submitter.CreatedAt).HasDefaultValueSql("now()");
        modelBuilder.Entity<Attendee>().Property(attendee => attendee.CreatedAt).HasDefaultValueSql("now()");
        modelBuilder.Entity<Document>().Property(document => document.CreatedAt).HasDefaultValueSql("now()");
    }
}