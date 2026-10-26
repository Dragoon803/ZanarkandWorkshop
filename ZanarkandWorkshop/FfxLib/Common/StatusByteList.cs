using System.ComponentModel;
using System.Runtime.CompilerServices;
using Xe.BinaryMapper;

namespace FFXProjectEditor.FfxLib.Common
{
    public class StatusByteList : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        // Keep the serialized properties in their original order.
        // Notify the editor so resistance edits participate in dirty tracking and history.
        private void SetValue(ref byte field, byte value, [CallerMemberName] string? propertyName = null)
        {
            if (field == value) return;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        // 25 statuses

        // Permanent
        private byte _death;
        [Data] public byte Death
        {
            get => _death;
            set => SetValue(ref _death, value);
        }
        private byte _zombie;
        [Data] public byte Zombie
        {
            get => _zombie;
            set => SetValue(ref _zombie, value);
        }
        private byte _petrify;
        [Data] public byte Petrify
        {
            get => _petrify;
            set => SetValue(ref _petrify, value);
        }
        private byte _poison;
        [Data] public byte Poison
        {
            get => _poison;
            set => SetValue(ref _poison, value);
        }
        private byte _breakPower;
        [Data] public byte BreakPower
        {
            get => _breakPower;
            set => SetValue(ref _breakPower, value);
        }
        private byte _breakMagic;
        [Data] public byte BreakMagic
        {
            get => _breakMagic;
            set => SetValue(ref _breakMagic, value);
        }
        private byte _breakArmor;
        [Data] public byte BreakArmor
        {
            get => _breakArmor;
            set => SetValue(ref _breakArmor, value);
        }
        private byte _breakMental;
        [Data] public byte BreakMental
        {
            get => _breakMental;
            set => SetValue(ref _breakMental, value);
        }
        private byte _confuse;
        [Data] public byte Confuse
        {
            get => _confuse;
            set => SetValue(ref _confuse, value);
        }
        private byte _berserk;
        [Data] public byte Berserk
        {
            get => _berserk;
            set => SetValue(ref _berserk, value);
        }
        private byte _provoke;
        [Data] public byte Provoke
        {
            get => _provoke;
            set => SetValue(ref _provoke, value);
        }
        private byte _threaten;
        [Data] public byte Threaten
        {
            get => _threaten;
            set => SetValue(ref _threaten, value);
        }

        // Temporal
        private byte _sleep;
        [Data] public byte Sleep
        {
            get => _sleep;
            set => SetValue(ref _sleep, value);
        }
        private byte _silence;
        [Data] public byte Silence
        {
            get => _silence;
            set => SetValue(ref _silence, value);
        }
        private byte _darkness;
        [Data] public byte Darkness
        {
            get => _darkness;
            set => SetValue(ref _darkness, value);
        }
        private byte _shell;
        [Data] public byte Shell
        {
            get => _shell;
            set => SetValue(ref _shell, value);
        }
        private byte _protect;
        [Data] public byte Protect
        {
            get => _protect;
            set => SetValue(ref _protect, value);
        }
        private byte _reflect;
        [Data] public byte Reflect
        {
            get => _reflect;
            set => SetValue(ref _reflect, value);
        }
        private byte _nulTide;
        [Data] public byte NulTide
        {
            get => _nulTide;
            set => SetValue(ref _nulTide, value);
        }
        private byte _nulBlaze;
        [Data] public byte NulBlaze
        {
            get => _nulBlaze;
            set => SetValue(ref _nulBlaze, value);
        }
        private byte _nulShock;
        [Data] public byte NulShock
        {
            get => _nulShock;
            set => SetValue(ref _nulShock, value);
        }
        private byte _nulFrost;
        [Data] public byte NulFrost
        {
            get => _nulFrost;
            set => SetValue(ref _nulFrost, value);
        }
        private byte _regen;
        [Data] public byte Regen
        {
            get => _regen;
            set => SetValue(ref _regen, value);
        }
        private byte _haste;
        [Data] public byte Haste
        {
            get => _haste;
            set => SetValue(ref _haste, value);
        }
        private byte _slow;
        [Data] public byte Slow
        {
            get => _slow;
            set => SetValue(ref _slow, value);
        }
    }
}
