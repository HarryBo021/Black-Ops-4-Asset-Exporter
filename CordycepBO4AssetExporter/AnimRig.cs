using System;
using System.Linq;
using System.Collections.Generic;
using System.ComponentModel;
using CordycepBO4AssetExporter.Core;

namespace CordycepBO4AssetExporter
{
    /// <summary>
    /// One model in the Animations tab's animated model setup: the first is the root (Brutus's body, the view arms), the
    /// rest are either merged into another part (joints of the same name become one - Brutus's head, which has its own
    /// joints down to tag_origin) or parented to one of its joints (a gun's tag_weapon under the arms' tag_weapon_right).
    /// </summary>
    public sealed class RigPart : INotifyPropertyChanged
    {
        public const string Root = "Root", Merge = "Merge into", ParentTo = "Parent to", Convert = "Conversion rig";
        public static readonly string[] Modes = { Root, Merge, ParentTo };

        /// <summary>A conversion rig row (Add conversion rig): the rig read from its Maya scene; the anims are written on its
        /// target skeleton.</summary>
        public Core.ConversionRig Conversion;
        public bool IsConversion { get { return Conversion != null; } }

        /// <summary>The How column's choices: a model's three, a conversion rig's own.</summary>
        public string[] ModeChoices { get { return IsConversion ? new[] { Convert } : Modes; } }

        public event PropertyChangedEventHandler PropertyChanged;
        void Notify(string p) { var h = PropertyChanged; if (h != null) h(this, new PropertyChangedEventArgs(p)); }

        string model = "", mode = Root, parent, joint, info = "";
        List<string> parentChoices = new List<string>(), jointChoices = new List<string>();

        /// <summary>The model's name, as the Assets tab lists it.</summary>
        public string Model { get { return model; } set { if (value == model) return; model = value ?? ""; Notify("Model"); } }

        public string Mode { get { return mode; } set { if (value == mode) return; mode = value; Notify("Mode"); Notify("UsesParent"); Notify("UsesJoint"); } }

        /// <summary>The part it's merged into / parented to.</summary>
        public string Parent { get { return parent; } set { if (value == parent) return; parent = value; Notify("Parent"); } }

        /// <summary>Parent to: the parent part's joint this model's root goes under.</summary>
        public string Joint { get { return joint; } set { if (value == joint) return; joint = value; Notify("Joint"); } }

        public bool UsesParent { get { return mode != Root && !IsConversion; } }
        public bool UsesJoint { get { return mode == ParentTo; } }

        string offset = "0, 0, 0", rotation = "0, 0, 0";
        /// <summary>Parent to: the model's root in the joint's space, "x, y, z" (inches) - filled from an attachment unique.</summary>
        public string Offset { get { return offset; } set { if (value == offset) return; offset = value ?? ""; Notify("Offset"); } }
        /// <summary>Parent to: the model's turn, "pitch, yaw, roll" (degrees).</summary>
        public string Rotation { get { return rotation; } set { if (value == rotation) return; rotation = value ?? ""; Notify("Rotation"); } }

        public static double[] ParseVec(string s)
        {
            var v = new double[3];
            var bits = (s ?? "").Split(new[] { ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < 3 && i < bits.Length; i++) double.TryParse(bits[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v[i]);
            return v;
        }

        public static string FormatVec(double[] v)
        {
            return string.Join(", ", v.Select(x => Math.Round(x, 4).ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        /// <summary>The other parts' models (what this one can merge into / parent to).</summary>
        public List<string> ParentChoices { get { return parentChoices; } set { parentChoices = value; Notify("ParentChoices"); } }

        /// <summary>The parent part's joints.</summary>
        public List<string> JointChoices { get { return jointChoices; } set { jointChoices = value; Notify("JointChoices"); } }

        /// <summary>The model's skeleton (null until it's found among the loaded models).</summary>
        public List<Bo4AssetExporter.ModelBone> Bones;

        /// <summary>"121 bones", or why it can't be used.</summary>
        public string Info { get { return info; } set { info = value; Notify("Info"); } }
    }

    /// <summary>A joint of the animated model in the Animations tab's joint tree (selected = exported; none selected = all).</summary>
    public sealed class JointNode : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        void Notify(string p) { var h = PropertyChanged; if (h != null) h(this, new PropertyChangedEventArgs(p)); }

        bool selected, expanded; // the tree starts collapsed
        /// <summary>As shown (a conversion rig's joints with their namespace, "t7:tag_weapon_right").</summary>
        public string Name { get; set; }
        /// <summary>As exported (BO3 joint names have no namespace).</summary>
        public string Key { get; set; }
        public JointNode Parent;
        public System.Collections.ObjectModel.ObservableCollection<JointNode> Children { get; } = new System.Collections.ObjectModel.ObservableCollection<JointNode>();
        public bool IsSelected { get { return selected; } set { if (value == selected) return; selected = value; Notify("IsSelected"); } }
        public bool IsExpanded { get { return expanded; } set { if (value == expanded) return; expanded = value; Notify("IsExpanded"); } }

        public IEnumerable<JointNode> Hierarchy()
        {
            yield return this;
            foreach (var c in Children) foreach (var d in c.Hierarchy()) yield return d;
        }
    }

    /// <summary>A joint an animation drives (Animations tab > joints > Animation): Missing = no model in the rig has it.</summary>
    public sealed class AnimJoint { public string Name { get; set; } public bool Missing { get; set; } }
}