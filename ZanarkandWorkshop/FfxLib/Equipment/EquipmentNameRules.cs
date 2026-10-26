using System;

namespace FFXProjectEditor.FfxLib.Equipment;

// Direct port of FFX.exe 007A1C20 / 007A0D30. See EQUIPMENT_NAME_MODEL_GHIDRA_ANALYSIS.md.
// Preserve branch priority and all-four-word membership, including hidden ability slots.
public static class EquipmentNameRules
{
    public static ushort Select(byte type, byte slots, byte flags, ReadOnlySpan<ushort> abilities)
    {
        if (type > 1 || abilities.Length != 4) throw new ArgumentException("Expected weapon/armor and four ability words.");
        return (ushort)(type == 0 ? Weapon(abilities, slots, flags) : Armor(abilities, slots, flags));
    }
    private static int Has(ReadOnlySpan<ushort> abilities, ushort id) => abilities.Contains(id) ? 1 : 0;
    private static int Weapon(ReadOnlySpan<ushort> abilities, byte slots, byte flags)
{
  int iVar1;
  int iVar2;
  int iVar3;
  int iVar4;
  int iVar5;
  int iVar6;
  int iVar7;
  int iVar8;
  int iVar9;
  int iVar10;
  int uVar11;
  
  iVar1 = Has(abilities,0x8065);
  iVar2 = Has(abilities,0x8064);
  iVar3 = Has(abilities,0x8063);
  iVar4 = Has(abilities,0x8062);
  iVar4 = iVar1 + iVar2 + iVar3 + iVar4;
  iVar1 = Has(abilities,0x8069);
  iVar2 = Has(abilities,0x8068);
  iVar3 = Has(abilities,0x8067);
  iVar5 = Has(abilities,0x8066);
  iVar5 = iVar1 + iVar2 + iVar3 + iVar5;
  iVar1 = Has(abilities,0x802a);
  iVar2 = Has(abilities,0x8026);
  iVar3 = Has(abilities,0x8022);
  iVar6 = Has(abilities,0x801e);
  iVar6 = iVar1 + iVar2 + iVar3 + iVar6;
  iVar1 = Has(abilities,0x804a);
  iVar2 = Has(abilities,0x8046);
  iVar3 = Has(abilities,0x8042);
  iVar7 = Has(abilities,0x803e);
  iVar8 = Has(abilities,0x803a);
  iVar9 = Has(abilities,0x8036);
  iVar10 = Has(abilities,0x802e);
  iVar10 = iVar1 + iVar2 + iVar3 + iVar7 + iVar8 + iVar9 + iVar10;
  if ((flags & 4) != 0) {
    return 0x5000;
  }
  if ((flags & 8) != 0) {
    return 0x5001;
  }
  iVar1 = Has(abilities,0x807a);
  if (iVar1 != 0) {
    return 0x5002;
  }
  if (3 < iVar6) {
    return 0x5003;
  }
  iVar1 = Has(abilities,0x8019);
  if (iVar1 != 0) {
    return 0x5004;
  }
  iVar1 = Has(abilities,0x800f);
  if (((iVar1 != 0) && ((iVar1 = Has(abilities,0x8013)) != 0)) &&
     ((iVar1 = Has(abilities,0x8011)) != 0)) {
    return 0x5005;
  }
  iVar1 = Has(abilities,0x800f);
  if ((iVar1 != 0) && ((iVar1 = Has(abilities,0x8011)) != 0)) {
    return 0x5006;
  }
  iVar1 = Has(abilities,0x800e);
  if ((iVar1 != 0) && ((iVar1 = Has(abilities,0x8012)) != 0)) {
    return 0x5007;
  }
  iVar1 = Has(abilities,0x800f);
  if (iVar1 != 0) {
    return 0x5008;
  }
  iVar1 = Has(abilities,0x800e);
  if (iVar1 != 0) {
    return 0x5009;
  }
  iVar1 = Has(abilities,0x8013);
  if (iVar1 != 0) {
    return 0x500a;
  }
  iVar1 = Has(abilities,0x8012);
  if (iVar1 != 0) {
    return 0x500b;
  }
  iVar1 = Has(abilities,0x8011);
  if (iVar1 != 0) {
    return 0x500c;
  }
  iVar1 = Has(abilities,0x8010);
  if (iVar1 != 0) {
    return 0x500d;
  }
  iVar1 = Has(abilities,0x800d);
  if (iVar1 != 0) {
    return 0x500f;
  }
  if (3 < iVar10) {
    return 0x5010;
  }
  if (3 < iVar4) {
    return 0x5013;
  }
  if (3 < iVar5) {
    return 0x5014;
  }
  if ((2 < iVar5) && ((iVar1 = Has(abilities,0x8006)) != 0)) {
    return 0x5015;
  }
  iVar1 = Has(abilities,0x800c);
  if (iVar1 != 0) {
    return 0x5016;
  }
  iVar1 = Has(abilities,0x801a);
  if (iVar1 != 0) {
    return 0x5017;
  }
  if (2 < iVar6) {
    return 0x5018;
  }
  if (2 < iVar10) {
    return 0x5019;
  }
  iVar1 = Has(abilities,0x8003);
  if (((iVar1 != 0) || ((iVar1 = Has(abilities,0x8004)) != 0)) &&
     ((iVar1 = Has(abilities,0x8005)) != 0)) {
    return 0x501a;
  }
  iVar1 = Has(abilities,0x8003);
  if (iVar1 != 0) {
    return 0x501b;
  }
  iVar1 = Has(abilities,0x8004);
  if (iVar1 != 0) {
    return 0x501b;
  }
  iVar1 = Has(abilities,0x8005);
  if (iVar1 != 0) {
    return 0x5020;
  }
  iVar1 = Has(abilities,0x8006);
  if (iVar1 != 0) {
    return 0x5021;
  }
  iVar1 = Has(abilities,0x8007);
  if (iVar1 != 0) {
    return 0x5022;
  }
  iVar1 = Has(abilities,0x8001);
  if (iVar1 != 0) {
    return 0x5023;
  }
  iVar1 = Has(abilities,0x8002);
  if (iVar1 != 0) {
    return 0x5024;
  }
  iVar1 = Has(abilities,0x802e);
  if (iVar1 != 0) {
    return 0x5025;
  }
  iVar1 = Has(abilities,0x804a);
  if (iVar1 != 0) {
    return 0x5026;
  }
  iVar1 = Has(abilities,0x8036);
  if (iVar1 == 0) {
    iVar1 = Has(abilities,0x803a);
    if (iVar1 != 0) {
      return 0x5028;
    }
    iVar1 = Has(abilities,0x803e);
    if (iVar1 != 0) {
      return 0x5029;
    }
    iVar1 = Has(abilities,0x8042);
    if (iVar1 != 0) {
      return 0x502a;
    }
    iVar1 = Has(abilities,0x8046);
    if (iVar1 != 0) {
      return 0x502b;
    }
    if (2 < iVar4) {
      return 0x502c;
    }
    if (2 < iVar5) {
      return 0x502d;
    }
    if (1 < iVar6) {
      return 0x502e;
    }
    uVar11 = 0;
    iVar1 = Has(abilities,0x802e);
    if ((iVar1 != 0) || ((iVar1 = Has(abilities,0x802f)) != 0)) {
      uVar11 = 1;
    }
    iVar1 = Has(abilities,0x8036);
    if ((iVar1 != 0) || ((iVar1 = Has(abilities,0x8037)) != 0)) {
      uVar11 = uVar11 + 1;
    }
    iVar1 = Has(abilities,0x803a);
    if ((iVar1 != 0) || ((iVar1 = Has(abilities,0x803b)) != 0)) {
      uVar11 = uVar11 + 1;
    }
    iVar1 = Has(abilities,0x803e);
    if ((iVar1 != 0) || ((iVar1 = Has(abilities,0x803f)) != 0)) {
      uVar11 = uVar11 + 1;
    }
    iVar1 = Has(abilities,0x8042);
    if ((iVar1 != 0) || ((iVar1 = Has(abilities,0x8043)) != 0)) {
      uVar11 = uVar11 + 1;
    }
    iVar1 = Has(abilities,0x8046);
    if ((iVar1 != 0) || ((iVar1 = Has(abilities,0x8047)) != 0)) {
      uVar11 = uVar11 + 1;
    }
    iVar1 = Has(abilities,0x804a);
    if ((iVar1 != 0) || ((iVar1 = Has(abilities,0x804b)) != 0)) {
      uVar11 = uVar11 + 1;
    }
    if (1 < uVar11) {
      return 0x502f;
    }
    iVar1 = Has(abilities,0x802f);
    if (iVar1 != 0) {
      return 0x5030;
    }
    iVar1 = Has(abilities,0x804b);
    if (iVar1 != 0) {
      return 0x5031;
    }
    iVar1 = Has(abilities,0x8037);
    if (iVar1 != 0) {
      return 0x5032;
    }
    iVar1 = Has(abilities,0x803b);
    if (iVar1 != 0) {
      return 0x5033;
    }
    iVar1 = Has(abilities,0x803f);
    if (iVar1 != 0) {
      return 0x5034;
    }
    iVar1 = Has(abilities,0x8043);
    if (iVar1 != 0) {
      return 0x5035;
    }
    iVar1 = Has(abilities,0x8047);
    if (iVar1 != 0) {
      return 0x5036;
    }
    iVar1 = Has(abilities,0x8000);
    if (iVar1 == 0) {
      iVar1 = Has(abilities,0x801e);
      if (iVar1 != 0) {
        return 0x5038;
      }
      iVar1 = Has(abilities,0x8022);
      if (iVar1 != 0) {
        return 0x5039;
      }
      iVar1 = Has(abilities,0x8026);
      if (iVar1 != 0) {
        return 0x503a;
      }
      iVar1 = Has(abilities,0x802a);
      if (iVar1 != 0) {
        return 0x503b;
      }
      iVar1 = Has(abilities,0x807c);
      if (iVar1 != 0) {
        return 0x501c;
      }
      iVar1 = Has(abilities,0x807d);
      if (iVar1 != 0) {
        return 0x501d;
      }
      iVar1 = Has(abilities,0x807e);
      if (iVar1 != 0) {
        return 0x501e;
      }
      iVar1 = Has(abilities,0x807f);
      if (iVar1 == 0) {
        if (3 < slots) {
          return 0x503c;
        }
        if ((0 < iVar5) && (0 < iVar4)) {
          return 0x503d;
        }
        if (1 < slots) {
          return 0x503e;
        }
        iVar1 = Has(abilities,0x8068);
        if ((iVar1 == 0) && ((iVar1 = Has(abilities,0x8069)) == 0)) {
          iVar1 = Has(abilities,0x8064);
          if ((iVar1 != 0) || ((iVar1 = Has(abilities,0x8065)) != 0)) {
            return 0x5040;
          }
          iVar1 = Has(abilities,0x8067);
          if (iVar1 != 0) {
            return 0x5041;
          }
          iVar1 = Has(abilities,0x8066);
          if (iVar1 == 0) {
            iVar1 = Has(abilities,0x8063);
            if (iVar1 != 0) {
              return 0x5043;
            }
            iVar1 = Has(abilities,0x8062);
            if (iVar1 == 0) {
              iVar1 = Has(abilities,0x800b);
              return 0x5046 - (iVar1 != 0 ? 1 : 0);
            }
            return 0x5044;
          }
          return 0x5042;
        }
        return 0x503f;
      }
      return 0x501f;
    }
    return 0x5037;
  }
  return 0x5027;
}
    private static int Armor(ReadOnlySpan<ushort> abilities, byte slots, byte flags)
{
  int bVar1;
  int iVar2;
  int iVar3;
  int iVar4;
  int iVar5;
  int iVar6;
  int iVar7;
  int iVar8;
  int iVar9;
  int iVar10;
  int iVar11;
  int iVar12;
  int iVar13;
  int iVar14;
  int iVar15;
  int iVar16;
  int iVar17;
  int iVar18;
  int iVar19;
  int uVar20;
  
  iVar2 = Has(abilities,0x800a);
  iVar3 = Has(abilities,0x8009);
  iVar4 = Has(abilities,0x8008);
  iVar5 = Has(abilities,0x802d);
  iVar6 = Has(abilities,0x8029);
  iVar7 = Has(abilities,0x8025);
  iVar8 = Has(abilities,0x8021);
  iVar8 = iVar5 + iVar6 + iVar7 + iVar8;
  iVar5 = Has(abilities,0x802c);
  iVar6 = Has(abilities,0x8028);
  iVar7 = Has(abilities,0x8024);
  iVar9 = Has(abilities,0x8020);
  iVar9 = iVar5 + iVar6 + iVar7 + iVar9;
  iVar5 = Has(abilities,0x8058);
  iVar6 = Has(abilities,0x8057);
  iVar7 = Has(abilities,0x8055);
  iVar10 = Has(abilities,0x8054);
  iVar10 = iVar5 + iVar6 + iVar7 + iVar10;
  iVar5 = Has(abilities,0x8052);
  iVar6 = Has(abilities,0x8050);
  iVar7 = Has(abilities,0x804e);
  iVar11 = Has(abilities,0x804c);
  iVar12 = Has(abilities,0x8048);
  iVar13 = Has(abilities,0x8044);
  iVar14 = Has(abilities,0x8040);
  iVar15 = Has(abilities,0x803c);
  iVar16 = Has(abilities,0x8038);
  iVar17 = Has(abilities,0x8034);
  iVar18 = Has(abilities,0x8030);
  iVar18 = iVar5 + iVar6 + iVar7 + iVar11 + iVar12 + iVar13 + iVar14 + iVar15 + iVar16 + iVar17 +
           iVar18;
  iVar5 = Has(abilities,0x806d);
  iVar6 = Has(abilities,0x806c);
  iVar7 = Has(abilities,0x806b);
  iVar11 = Has(abilities,0x806a);
  iVar11 = iVar5 + iVar6 + iVar7 + iVar11;
  iVar5 = Has(abilities,0x8071);
  iVar6 = Has(abilities,0x8070);
  iVar7 = Has(abilities,0x806f);
  iVar12 = Has(abilities,0x806e);
  iVar12 = iVar5 + iVar6 + iVar7 + iVar12;
  iVar5 = Has(abilities,0x8075);
  iVar6 = Has(abilities,0x8074);
  iVar7 = Has(abilities,0x8073);
  iVar13 = Has(abilities,0x8072);
  iVar13 = iVar5 + iVar6 + iVar7 + iVar13;
  iVar5 = Has(abilities,0x8079);
  iVar6 = Has(abilities,0x8078);
  iVar7 = Has(abilities,0x8077);
  iVar14 = Has(abilities,0x8076);
  iVar14 = iVar5 + iVar6 + iVar7 + iVar14;
  iVar6 = Has(abilities,0x8061);
  iVar7 = Has(abilities,0x8060);
  iVar15 = Has(abilities,0x805f);
  iVar5 = Has(abilities,0x805e);
  iVar5 = iVar6 + iVar7 + iVar15 + iVar5;
  iVar6 = Has(abilities,0x805d);
  iVar7 = Has(abilities,0x805c);
  iVar15 = Has(abilities,0x805b);
  iVar16 = Has(abilities,0x805a);
  iVar17 = Has(abilities,0x8059);
  iVar19 = Has(abilities,0x8017);
  if ((iVar19 != 0) && ((iVar19 = Has(abilities,0x8018)) != 0)) {
    return 0x504a;
  }
  iVar19 = Has(abilities,0x8080);
  if (iVar19 != 0) {
    return 0x509e;
  }
  iVar19 = Has(abilities,0x8017);
  if (iVar19 != 0) {
    return 0x504b;
  }
  iVar19 = Has(abilities,0x8018);
  if (iVar19 != 0) {
    return 0x504c;
  }
  if (3 < iVar8) {
    return 0x504d;
  }
  if (3 < iVar9) {
    return 0x504e;
  }
  if (3 < iVar10) {
    return 0x504f;
  }
  if (2 < iVar2 + iVar3 + iVar4) {
    return 0x5050;
  }
  iVar2 = Has(abilities,0x8008);
  if ((iVar2 != 0) && ((iVar2 = Has(abilities,0x8009)) != 0)) {
    return 0x5051;
  }
  if (3 < iVar18) {
    return 0x5052;
  }
  if (3 < iVar11) {
    return 0x5053;
  }
  if (3 < iVar12) {
    return 0x5054;
  }
  if (3 < iVar13) {
    return 0x5055;
  }
  if (3 < iVar14) {
    return 0x5056;
  }
  iVar2 = Has(abilities,0x8016);
  if (iVar2 != 0) {
    return 0x5057;
  }
  iVar2 = Has(abilities,0x8015);
  if (iVar2 != 0) {
    return 0x5058;
  }
  iVar2 = Has(abilities,0x801b);
  if ((iVar2 != 0) && ((iVar2 = Has(abilities,0x801c)) != 0)) {
    return 0x5059;
  }
  iVar2 = Has(abilities,0x8056);
  if (2 < iVar2 + iVar10) {
    return 0x505a;
  }
  if (2 < iVar8) {
    return 0x505b;
  }
  iVar2 = Has(abilities,0x801b);
  if (iVar2 != 0) {
    return 0x505c;
  }
  iVar2 = Has(abilities,0x801c);
  if (iVar2 != 0) {
    return 0x505d;
  }
  iVar2 = Has(abilities,0x800a);
  if (iVar2 != 0) {
    return 0x505e;
  }
  iVar2 = Has(abilities,0x8009);
  if (iVar2 != 0) {
    return 0x505f;
  }
  if (3 < iVar5) {
    return 0x5060;
  }
  iVar5 = iVar6 + iVar7 + iVar15 + iVar16 + iVar17 + iVar5;
  if (3 < iVar5) {
    return 0x5061;
  }
  if (2 < iVar18) {
    return 0x5062;
  }
  iVar2 = Has(abilities,0x801d);
  if (iVar2 != 0) {
    return 0x5063;
  }
  iVar2 = Has(abilities,0x8008);
  if (iVar2 != 0) {
    return 0x5064;
  }
  if (2 < iVar9) {
    return 0x5065;
  }
  if (2 < iVar5) {
    return 0x5066;
  }
  iVar2 = Has(abilities,0x8056);
  if (iVar2 + iVar10 < 2) {
    if (1 < iVar5) {
      return 0x5068;
    }
    iVar5 = Has(abilities,0x8057);
    if (iVar5 != 0) {
      return 0x5069;
    }
    iVar5 = Has(abilities,0x805c);
    if (iVar5 != 0) {
      return 0x5069;
    }
    iVar5 = Has(abilities,0x8056);
    if (iVar5 != 0) {
      return 0x506a;
    }
    iVar5 = Has(abilities,0x805b);
    if (iVar5 != 0) {
      return 0x506a;
    }
    iVar5 = Has(abilities,0x8058);
    if (iVar5 != 0) {
      return 0x506b;
    }
    iVar5 = Has(abilities,0x805d);
    if (iVar5 != 0) {
      return 0x506b;
    }
    iVar5 = Has(abilities,0x8054);
    if (iVar5 != 0) {
      return 0x506c;
    }
    iVar5 = Has(abilities,0x8059);
    if (iVar5 != 0) {
      return 0x506c;
    }
    iVar5 = Has(abilities,0x8055);
    if (iVar5 != 0) {
      return 0x506d;
    }
    iVar5 = Has(abilities,0x805a);
    if (iVar5 != 0) {
      return 0x506d;
    }
    iVar5 = Has(abilities,0x8007);
    if (iVar5 != 0) {
      return 0x506e;
    }
    if (2 < iVar11) {
      return 0x506f;
    }
    if (2 < iVar12) {
      return 0x5070;
    }
    if (2 < iVar13) {
      return 0x5071;
    }
    if (iVar14 < 3) {
      uVar20 = 0;
      iVar5 = Has(abilities,0x8021);
      if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x8020)) != 0)) {
        uVar20 = 1;
      }
      iVar5 = Has(abilities,0x8025);
      if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x8024)) != 0)) {
        uVar20 = uVar20 + 1;
      }
      iVar5 = Has(abilities,0x8029);
      if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x8028)) != 0)) {
        uVar20 = uVar20 + 1;
      }
      iVar5 = Has(abilities,0x802d);
      if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x802c)) != 0)) {
        uVar20 = uVar20 + 1;
      }
      if (1 < uVar20) {
        return 0x5073;
      }
      if (1 < iVar18) {
        return 0x5074;
      }
      iVar5 = Has(abilities,0x8021);
      if (iVar5 != 0) {
        return 0x5075;
      }
      iVar5 = Has(abilities,0x8025);
      if (iVar5 != 0) {
        return 0x5076;
      }
      iVar5 = Has(abilities,0x8029);
      if (iVar5 != 0) {
        return 0x5077;
      }
      iVar5 = Has(abilities,0x802d);
      if (iVar5 != 0) {
        return 0x5078;
      }
      iVar5 = Has(abilities,0x8052);
      if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x8053)) != 0)) {
        return 0x5079;
      }
      iVar5 = Has(abilities,0x804e);
      if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x804f)) != 0)) {
        return 0x507a;
      }
      iVar5 = Has(abilities,0x8050);
      if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x8051)) != 0)) {
        return 0x507b;
      }
      iVar5 = Has(abilities,0x804c);
      if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x804d)) != 0)) {
        return 0x507c;
      }
      iVar5 = Has(abilities,0x8030);
      if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x8031)) != 0)) {
        return 0x507d;
      }
      iVar5 = Has(abilities,0x8034);
      if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x8035)) != 0)) {
        return 0x507e;
      }
      iVar5 = Has(abilities,0x8038);
      if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x8039)) != 0)) {
        return 0x507f;
      }
      iVar5 = Has(abilities,0x803c);
      if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x803d)) != 0)) {
        return 0x5080;
      }
      iVar5 = Has(abilities,0x8040);
      if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x8041)) != 0)) {
        return 0x5081;
      }
      iVar5 = Has(abilities,0x8044);
      if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x8045)) != 0)) {
        return 0x5082;
      }
      iVar5 = Has(abilities,0x8048);
      if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x8049)) != 0)) {
        return 0x5083;
      }
      iVar5 = Has(abilities,0x8020);
      if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x801f)) != 0)) {
        return 0x5084;
      }
      iVar5 = Has(abilities,0x8024);
      if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x8023)) != 0)) {
        return 0x5085;
      }
      iVar5 = Has(abilities,0x8028);
      if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x8027)) != 0)) {
        return 0x5086;
      }
      iVar5 = Has(abilities,0x802c);
      if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x802b)) != 0)) {
        return 0x5087;
      }
      iVar5 = Has(abilities,0x805e);
      if (iVar5 != 0) {
        return 0x5088;
      }
      iVar5 = Has(abilities,0x8061);
      if (iVar5 == 0) {
        iVar5 = Has(abilities,0x8060);
        if (iVar5 != 0) {
          return 0x508a;
        }
        iVar5 = Has(abilities,0x805f);
        if (iVar5 != 0) {
          return 0x508b;
        }
        if (3 < iVar14 + iVar13) {
          return 0x508c;
        }
        bVar1 = slots;
        if (3 < bVar1) {
          return 0x508d;
        }
        if ((0 < iVar11) && (0 < iVar12)) {
          return 0x508e;
        }
        if (1 < iVar11) {
          return 0x508f;
        }
        if (1 < iVar12) {
          return 0x5090;
        }
        if (1 < iVar13) {
          return 0x5091;
        }
        if (1 < iVar14) {
          return 0x5092;
        }
        iVar5 = Has(abilities,0x806c);
        if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x806d)) != 0)) {
          return 0x5093;
        }
        iVar5 = Has(abilities,0x8070);
        if ((iVar5 == 0) && ((iVar5 = Has(abilities,0x8071)) == 0)) {
          iVar5 = Has(abilities,0x8078);
          if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x8079)) != 0)) {
            return 0x5095;
          }
          iVar5 = Has(abilities,0x8074);
          if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x8075)) != 0)) {
            return 0x5096;
          }
          if (2 < bVar1) {
            return 0x5097;
          }
          iVar5 = Has(abilities,0x806a);
          if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x806b)) != 0)) {
            return 0x5098;
          }
          iVar5 = Has(abilities,0x806e);
          if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x806f)) != 0)) {
            return 0x5099;
          }
          iVar5 = Has(abilities,0x8076);
          if ((iVar5 != 0) || ((iVar5 = Has(abilities,0x8077)) != 0)) {
            return 0x509a;
          }
          iVar5 = Has(abilities,0x8072);
          if ((iVar5 == 0) && ((iVar5 = Has(abilities,0x8073)) == 0)) {
            return (bVar1 < 2 ? 1 : 0) + 0x509c;
          }
          return 0x509b;
        }
        return 0x5094;
      }
      return 0x5089;
    }
    return 0x5072;
  }
  return 0x5067;
}
}
