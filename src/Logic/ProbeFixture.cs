using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GoodForBusiness.Logic
{
    /// <summary>One probe grid as text: the Company moon's columns, recorded in the game and replayed in a test.</summary>
    public sealed class ProbeFixtureData
    {
        public int Half;
        public float Cell, OriginX, OriginZ, SeedX, SeedZ, SeedFloorY;
        public ProbeCell[] Cells = new ProbeCell[0];
        /// <summary>Layer and collider name of each hit, by column index, in the order of the column's hits (for reading only).</summary>
        public Dictionary<int, string> Notes = new Dictionary<int, string>();
    }

    /// <summary>
    /// The recorder format. A header line <c>probe half cell ox oz seedX seedZ seedFloorY</c>, then one line per column that has any
    /// hit or open sea: <c>ix iz flags y:normalY:layer:name ...</c>. Flags are letters: W water, K keep-out, S open sea; "-" for none.
    /// Hits are listed lowest first. Names have no spaces.
    /// </summary>
    public static class ProbeFixture
    {
        private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        private static float P(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        public static string Write(ProbeFixtureData d, Func<int, int, string[]?>? hitNotes = null)
        {
            var sb = new StringBuilder();
            sb.Append("probe ").Append(d.Half).Append(' ').Append(F(d.Cell)).Append(' ').Append(F(d.OriginX)).Append(' ').Append(F(d.OriginZ))
              .Append(' ').Append(F(d.SeedX)).Append(' ').Append(F(d.SeedZ)).Append(' ').Append(float.IsNaN(d.SeedFloorY) ? "nan" : F(d.SeedFloorY)).Append('\n');
            for (int iz = -d.Half; iz <= d.Half; iz++)
                for (int ix = -d.Half; ix <= d.Half; ix++)
                {
                    var c = d.Cells[ProbeGrid.CellIndex(d.Half, ix, iz)];
                    if (!c.Hit && !c.OpenSea) continue;
                    var flags = (c.Water ? "W" : "") + (c.KeepOut ? "K" : "") + (c.OpenSea ? "S" : "");
                    sb.Append(ix).Append(' ').Append(iz).Append(' ').Append(flags.Length == 0 ? "-" : flags);
                    var notes = hitNotes?.Invoke(ix, iz);
                    var hits = c.Alts != null && c.Alts.Length > 0 ? c.Alts : (c.Hit ? new[] { new ProbeHit { Y = c.Y, NormalY = c.NormalY } } : new ProbeHit[0]);
                    for (int i = 0; i < hits.Length; i++)
                    {
                        string note = notes != null && i < notes.Length ? notes[i] : "0:-";
                        sb.Append(' ').Append(F(hits[i].Y)).Append(':').Append(F(hits[i].NormalY)).Append(':').Append(note.Replace(' ', '_'));
                    }
                    sb.Append('\n');
                }
            return sb.ToString();
        }

        public static ProbeFixtureData Parse(string text)
        {
            var lines = text.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            var h = lines[0].Split(' ');
            if (h.Length < 8 || h[0] != "probe") throw new FormatException("not a probe fixture");
            var d = new ProbeFixtureData
            {
                Half = int.Parse(h[1], CultureInfo.InvariantCulture), Cell = P(h[2]), OriginX = P(h[3]), OriginZ = P(h[4]),
                SeedX = P(h[5]), SeedZ = P(h[6]), SeedFloorY = h[7] == "nan" ? float.NaN : P(h[7]),
            };
            d.Cells = new ProbeCell[(d.Half * 2 + 1) * (d.Half * 2 + 1)];
            for (int li = 1; li < lines.Length; li++)
            {
                var t = lines[li].Split(' ');
                int ix = int.Parse(t[0], CultureInfo.InvariantCulture), iz = int.Parse(t[1], CultureInfo.InvariantCulture);
                var c = new ProbeCell { Water = t[2].Contains('W'), KeepOut = t[2].Contains('K'), OpenSea = t[2].Contains('S') };
                var hits = new List<ProbeHit>();
                for (int i = 3; i < t.Length; i++)
                {
                    var p = t[i].Split(':');
                    hits.Add(new ProbeHit { Y = P(p[0]), NormalY = P(p[1]) });
                }
                if (hits.Count > 0)
                {
                    c.Hit = true;
                    c.Alts = hits.Count > 1 ? hits.ToArray() : null;
                    // Default floor: the highest standable hit (what a one-hit column gives).
                    var top = hits[hits.Count - 1];
                    c.Y = top.Y; c.NormalY = top.NormalY;
                }
                d.Cells[ProbeGrid.CellIndex(d.Half, ix, iz)] = c;
            }
            return d;
        }

        public static ProbeGrid Build(ProbeFixtureData d) =>
            ProbeGrid.FromCells(d.Half, d.Cell, d.OriginX, d.OriginZ, d.SeedX, d.SeedZ, d.Cells, d.SeedFloorY);
    }
}
