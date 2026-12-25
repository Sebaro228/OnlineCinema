using Azure.Core;
using Domain.Linking;
using Domain.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DAL.Context
{
    public class CinemaContext : IdentityDbContext<User>
    {
        public CinemaContext(DbContextOptions<CinemaContext> options) : base(options) { }

        public DbSet<Film> Films { get; set; }
        public DbSet<Trailer> Trailers { get; set; }
        public DbSet<Participant> Participants { get; set; }
        public DbSet<Ticket> Tickets { get; set; }
        public DbSet<Message> Messages { get; set; }
        public DbSet<Subscription> Subscriptions { get; set; }
        public DbSet<Tariff> Tariffs { get; set; }
        public DbSet<RefreshToken> RefreshTokens { get; set; }
        


        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Film>()
                .HasMany(f => f.Trailers)
                .WithOne(t => t.Film)
                .HasForeignKey(t => t.FilmId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<FilmParticipation>()
                .HasOne(fp => fp.Film)
                .WithMany(f => f.Participations)
                .HasForeignKey(fp => fp.FilmId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<FilmParticipation>()
                .HasOne(fp => fp.Participant)
                .WithMany(p => p.Participations)
                .HasForeignKey(fp => fp.ParticipantId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<UserFilmTimecode>()
                .HasOne(uft => uft.Film)
                .WithMany(f => f.Timecodes)
                .HasForeignKey(uft => uft.FilmId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<UserFilmTimecode>()
                .HasOne(uft => uft.User)
                .WithMany(u => u.Timecodes)
                .HasForeignKey(uft => uft.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<FilmParticipation>()
                .HasIndex(fp => new { fp.FilmId, fp.ParticipantId, fp.ParticipantRoles })
                .IsUnique();

            modelBuilder.Entity<User>()
                .HasMany(u => u.Favorites)
                .WithMany(f => f.FavoritedBy);

            modelBuilder.Entity<User>()
                .HasOne(u => u.Subscription)
                .WithOne(s => s.User)
                .HasForeignKey<Subscription>(s => s.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.HasDbFunction( typeof(CinemaContext).GetMethod(nameof(GetTitleSimilarity))! )
                .HasName("JARO_WINKLER_SIMILARITY")
                .IsBuiltIn();

            modelBuilder.Entity<Film>()
                .HasOne(f => f.RequiredTariff)
                .WithMany(t => t.Films)
                .HasForeignKey(f => f.RequiredTariffId)
                .OnDelete(DeleteBehavior.Cascade);
        }

        public static int GetTitleSimilarity(string first, string second)
            => throw new NotSupportedException();
    }
}