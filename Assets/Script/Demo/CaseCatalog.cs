using System;
using System.Linq;
using UnityEngine;

namespace SisterDemo
{
    [Serializable]
    internal sealed class CaseCatalog
    {
        public Group[] groups;
        public string[] opening;

        [Serializable]
        internal sealed class Group
        {
            public string name;
            public Feature[] options;
        }

        [Serializable]
        internal sealed class Feature
        {
            public string id;
            public string label;
            public string hint;
            public string line;
            public string[] directWords;
        }

        public Feature[] Draw(Feature[] previous)
        {
            // Draw uniformly from the mixed-radix catalog, excluding the preceding case.
            int combinations = groups.Aggregate(1, (count, group) => count * group.options.Length);
            int previousIndex = -1;
            if (previous != null)
            {
                previousIndex = 0;
                for (int i = 0; i < groups.Length; i++)
                    previousIndex = previousIndex * groups[i].options.Length + Array.IndexOf(groups[i].options, previous[i]);
            }

            int index = UnityEngine.Random.Range(0, combinations - (previousIndex >= 0 ? 1 : 0));
            if (previousIndex >= 0 && index >= previousIndex)
                index++;

            var selected = new Feature[groups.Length];
            for (int i = groups.Length - 1; i >= 0; i--)
            {
                Feature[] options = groups[i].options;
                selected[i] = options[index % options.Length];
                index /= options.Length;
            }
            return selected;
        }
    }
}
