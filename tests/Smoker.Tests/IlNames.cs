using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace Smoker.Tests
{
    /// <summary>The members a compiled client method calls or stores, by name, read from the DLL's metadata: nothing it names is loaded
    /// (BepInEx, EFT and most of Unity aren't loadable in the test host).</summary>
    internal static class Il
    {
        public static readonly string[] Calls = { "call", "callvirt", "newobj", "ldftn" };
        public static readonly string[] Stores = { "stfld", "stsfld" };

        private static readonly Dictionary<short, OpCode> ByValue = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(f => (OpCode)f.GetValue(null)).ToDictionary(o => o.Value);

        private static readonly Lazy<(PEReader Pe, MetadataReader Md)> Client = new Lazy<(PEReader, MetadataReader)>(() =>
        {
            var pe = new PEReader(File.OpenRead(typeof(Smoker.Client.PropLayout).Assembly.Location));
            return (pe, pe.GetMetadataReader());
        });

        /// <summary>(declaring type, member) for each operand of the given opcodes in the methods of `type` (and its nested types); `method`
        /// narrows it to methods of that name.</summary>
        public static IEnumerable<(string Type, string Name)> Members(string type, string[] opcodes, string method = null)
        {
            var (pe, md) = Client.Value;
            foreach (var th in md.TypeDefinitions)
            {
                var t = md.GetTypeDefinition(th);
                if (!IsOrIn(md, t, type))
                {
                    continue;
                }

                foreach (var mh in t.GetMethods())
                {
                    var m = md.GetMethodDefinition(mh);
                    if (m.RelativeVirtualAddress == 0 || (method != null && md.GetString(m.Name) != method))
                    {
                        continue;
                    }

                    var il = pe.GetMethodBody(m.RelativeVirtualAddress).GetILBytes();
                    foreach (var token in Tokens(il, opcodes))
                    {
                        yield return Name(md, MetadataTokens.EntityHandle(token));
                    }
                }
            }
        }

        private static bool IsOrIn(MetadataReader md, TypeDefinition t, string name)
        {
            for (;;)
            {
                if (md.GetString(t.Name) == name)
                {
                    return true;
                }

                var outer = t.GetDeclaringType();
                if (outer.IsNil)
                {
                    return false;
                }

                t = md.GetTypeDefinition(outer);
            }
        }

        private static (string, string) Name(MetadataReader md, EntityHandle h)
        {
            switch (h.Kind)
            {
                case HandleKind.MethodDefinition:
                {
                    var m = md.GetMethodDefinition((MethodDefinitionHandle)h);
                    return (md.GetString(md.GetTypeDefinition(m.GetDeclaringType()).Name), md.GetString(m.Name));
                }
                case HandleKind.FieldDefinition:
                {
                    var f = md.GetFieldDefinition((FieldDefinitionHandle)h);
                    return (md.GetString(md.GetTypeDefinition(f.GetDeclaringType()).Name), md.GetString(f.Name));
                }
                case HandleKind.MemberReference:
                {
                    var r = md.GetMemberReference((MemberReferenceHandle)h);
                    return (TypeName(md, r.Parent), md.GetString(r.Name));
                }
                case HandleKind.MethodSpecification:
                    return Name(md, md.GetMethodSpecification((MethodSpecificationHandle)h).Method);
                default:
                    return ("?", "?");
            }
        }

        private static string TypeName(MetadataReader md, EntityHandle h)
        {
            switch (h.Kind)
            {
                case HandleKind.TypeReference: return md.GetString(md.GetTypeReference((TypeReferenceHandle)h).Name);
                case HandleKind.TypeDefinition: return md.GetString(md.GetTypeDefinition((TypeDefinitionHandle)h).Name);
                case HandleKind.TypeSpecification:
                {
                    // a generic instance: its generic type's name (e.g. List`1)
                    var blob = md.GetBlobReader(md.GetTypeSpecification((TypeSpecificationHandle)h).Signature);
                    if (blob.ReadSignatureTypeCode() == SignatureTypeCode.GenericTypeInstance)
                    {
                        blob.ReadSignatureTypeCode();
                        return TypeName(md, blob.ReadTypeHandle());
                    }

                    return "?";
                }
                case HandleKind.MethodDefinition:
                    return md.GetString(md.GetTypeDefinition(md.GetMethodDefinition((MethodDefinitionHandle)h).GetDeclaringType()).Name);
                default:
                    return "?";
            }
        }

        private static IEnumerable<int> Tokens(byte[] il, string[] opcodes)
        {
            var i = 0;
            while (i < il.Length)
            {
                short value = il[i++];
                if (value == 0xFE)
                {
                    value = (short)(0xFE00 | il[i++]);
                }

                var op = ByValue[value];
                int size;
                switch (op.OperandType)
                {
                    case OperandType.InlineNone: size = 0; break;
                    case OperandType.ShortInlineBrTarget:
                    case OperandType.ShortInlineI:
                    case OperandType.ShortInlineVar: size = 1; break;
                    case OperandType.InlineVar: size = 2; break;
                    case OperandType.InlineI8:
                    case OperandType.InlineR: size = 8; break;
                    case OperandType.InlineSwitch: size = 4 + BitConverter.ToInt32(il, i) * 4; break;
                    default: size = 4; break;
                }

                if (opcodes.Contains(op.Name))
                {
                    yield return BitConverter.ToInt32(il, i);
                }

                i += size;
            }
        }
    }
}
