using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using ReplaceAssy.Models;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace ReplaceAssy.Services
{
    public sealed class SolidWorksAssemblyService
    {
        public IReadOnlyList<AssemblyComponentInfo> GetTopLevelComponents()
        {
            IAssemblyDoc assembly = GetActiveAssembly();
            var result = new List<AssemblyComponentInfo>();
            object[] components = assembly.GetComponents(true) as object[];

            if (components != null)
            {
                foreach (object item in components)
                {
                    var component = item as IComponent2;
                    if (component == null)
                    {
                        continue;
                    }

                    result.Add(new AssemblyComponentInfo(component.Name2, component.GetPathName()));
                }
            }

            return result
                .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        public string GetActiveAssemblyPath()
        {
            var model = (IModelDoc2)GetActiveAssembly();
            string path = model.GetPathName();
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new InvalidOperationException("Save the active SOLIDWORKS assembly before using PDM check out/check in.");
            }

            return path;
        }

        public void ReplaceTopLevelComponent(string currentComponentNumber, string replacementPath, bool replaceAllInstances)
        {
            IAssemblyDoc assembly = GetActiveAssembly();
            var model = (IModelDoc2)assembly;
            IComponent2 component = FindTopLevelComponent(assembly, currentComponentNumber);

            model.ClearSelection2(true);
            if (!component.Select4(false, null, false))
            {
                throw new InvalidOperationException("Could not select component '" + component.Name2 + "'.");
            }

            bool replaced = assembly.ReplaceComponents2(
                replacementPath,
                string.Empty,
                replaceAllInstances,
                (int)swReplaceComponentsConfiguration_e.swReplaceComponentsConfiguration_MatchName,
                true);

            if (!replaced)
            {
                throw new InvalidOperationException("SOLIDWORKS did not replace the selected component.");
            }

            model.EditRebuild3();
        }

        private static IComponent2 FindTopLevelComponent(IAssemblyDoc assembly, string componentNumber)
        {
            string trimmed = componentNumber.Trim();
            bool hasExtension = trimmed.EndsWith(".sldasm", StringComparison.OrdinalIgnoreCase) ||
                                trimmed.EndsWith(".sldprt", StringComparison.OrdinalIgnoreCase);

            object[] components = assembly.GetComponents(true) as object[];

            if (components == null || components.Length == 0)
            {
                throw new InvalidOperationException("No top-level components were found in the active assembly.");
            }

            foreach (object item in components)
            {
                var component = item as IComponent2;
                if (component == null)
                {
                    continue;
                }

                string componentPath = component.GetPathName();
                string componentFileName = Path.GetFileName(componentPath);
                string componentName = component.Name2 ?? string.Empty;

                if (hasExtension)
                {
                    if (string.Equals(componentFileName, trimmed, StringComparison.OrdinalIgnoreCase))
                    {
                        return component;
                    }
                }
                else
                {
                    string componentFileNameWithoutExt = Path.GetFileNameWithoutExtension(componentPath);
                    if (string.Equals(componentFileNameWithoutExt, trimmed, StringComparison.OrdinalIgnoreCase) ||
                        componentName.IndexOf(trimmed, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return component;
                    }
                }
            }

            throw new FileNotFoundException(
                "Top-level component '" + trimmed + "' was not found in the active assembly. " +
                "If it is nested, open the parent sub-assembly and run the tool there.");
        }

        private static IAssemblyDoc GetActiveAssembly()
        {
            var swApp = Marshal.GetActiveObject("SldWorks.Application") as SldWorks;
            if (swApp == null)
            {
                throw new InvalidOperationException("SOLIDWORKS is not running.");
            }

            var model = swApp.ActiveDoc as IModelDoc2;
            if (model == null)
            {
                throw new InvalidOperationException("SOLIDWORKS is running, but no document is active.");
            }

            if (model.GetType() != (int)swDocumentTypes_e.swDocASSEMBLY)
            {
                throw new InvalidOperationException("The active SOLIDWORKS document is not an assembly.");
            }

            return (IAssemblyDoc)model;
        }
    }
}
