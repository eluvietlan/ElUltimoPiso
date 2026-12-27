using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace UltimoPiso
{
    /// <summary>
    /// Lee o escribe un estado con el mismo código en los dos sentidos.
    /// El anfitrión escribe; los clientes leen.
    /// </summary>
    public class StateStream
    {
        readonly MemoryStream memory;
        readonly BinaryWriter writer;
        readonly BinaryReader reader;

        public bool Writing => writer != null;

        public StateStream()
        {
            memory = new MemoryStream();
            writer = new BinaryWriter(memory);
        }

        public StateStream(byte[] data)
        {
            memory = new MemoryStream(data);
            reader = new BinaryReader(memory);
        }

        public byte[] ToArray() { return memory.ToArray(); }

        public void Sync(ref float v) { if (Writing) writer.Write(v); else v = reader.ReadSingle(); }
        public void Sync(ref bool v) { if (Writing) writer.Write(v); else v = reader.ReadBoolean(); }
        public void Sync(ref string v) { if (Writing) writer.Write(v ?? ""); else v = reader.ReadString(); }

        /// <summary>Entero corto: identificadores, contadores y estados.</summary>
        public void Sync(ref int v) { if (Writing) writer.Write((short)v); else v = reader.ReadInt16(); }

        public void Sync(ref Vector3 v)
        {
            Sync(ref v.x);
            Sync(ref v.y);
            Sync(ref v.z);
        }

        public void Sync(List<int> list)
        {
            int n = list.Count;
            Sync(ref n);
            if (!Writing) list.Clear();
            for (int i = 0; i < n; i++)
            {
                int v = Writing ? list[i] : 0;
                Sync(ref v);
                if (!Writing) list.Add(v);
            }
        }
    }
}
