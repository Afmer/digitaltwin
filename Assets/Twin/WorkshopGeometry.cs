using System.Collections.Generic;
using UnityEngine;

namespace Workshop
{
    /// <summary>Сокращает число вызовов отрисовки в Play, сохраняя возможность редактировать детали по отдельности.</summary>
    internal static class WorkshopGeometry
    {
        /// <summary>
        /// Группирует детали по подвижному узлу и материалу. Для трёх и более деталей создаёт
        /// общую сетку в координатах узла и отключает исходные компоненты отрисовки.
        /// </summary>
        /// <param name="line">Участок, по шарнирам и механизмам которого определяются границы групп.</param>
        /// <param name="owned">Список созданных сеток, которые участок освободит при уничтожении.</param>
        public static void Combine(Line line, List<Mesh> owned)
        {
            var roots = new HashSet<Transform>
            {
                line.cart, line.table, line.carriage, line.spindle, line.ram,
                line.signal.transform, line.limit.transform, line.part,
                line.billet.transform, line.flange.transform, line.bridge, line.pusher
            };
            foreach(Transform section in line.transform) roots.Add(section);
            foreach(Transform blank in line.queue) roots.Add(blank);
            foreach(Transform roller in line.inRolls) roots.Add(roller);
            foreach(Transform roller in line.outRolls) roots.Add(roller);
            if (line.dockRolls)
                foreach(Transform roller in line.dockRolls) roots.Add(roller);
            foreach(var arm in new[] {line.loader, line.unloader})
            {
                roots.Add(arm.turret);
                roots.Add(arm.shoulder);
                roots.Add(arm.elbow);
                roots.Add(arm.wrist);
                roots.Add(arm.tool);
                roots.Add(arm.leftJaw);
                roots.Add(arm.rightJaw);
            }

            var groups = new Dictionary<(Transform root, Material paint), List<MeshFilter>>();
            foreach(var filter in line.GetComponentsInChildren<MeshFilter>(true))
            {
                if(!filter.sharedMesh || !filter.sharedMesh.isReadable || filter.sharedMesh.subMeshCount!=1 ||
                   !filter.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled) continue;
                var root = filter.transform;
                while(root && !roots.Contains(root)) root=root.parent;
                if(!root) continue;
                var key = (root, renderer.sharedMaterial);
                if(!groups.TryGetValue(key,out var group)) groups.Add(key,group=new List<MeshFilter>());
                group.Add(filter);
            }

            foreach(var entry in groups)
            {
                var group = entry.Value;
                if(group.Count < 3) continue;
                var (root, paint) = entry.Key;
                var pieces = new CombineInstance[group.Count];
                var toRoot = root.worldToLocalMatrix;
                int vertices=0;
                for(int i=0;i<group.Count;i++)
                {
                    pieces[i].mesh=group[i].sharedMesh;
                    pieces[i].transform=toRoot*group[i].transform.localToWorldMatrix;
                    vertices+=pieces[i].mesh.vertexCount;
                }
                var mesh = new Mesh { name=paint.name+" · "+root.name };
                if(vertices>65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.CombineMeshes(pieces);
                mesh.UploadMeshData(true);
                owned.Add(mesh);
                var batch = new GameObject(mesh.name);
                batch.transform.SetParent(root,false);
                batch.AddComponent<MeshFilter>().sharedMesh=mesh;
                batch.AddComponent<MeshRenderer>().sharedMaterial=paint;
                foreach(var filter in group) filter.GetComponent<MeshRenderer>().enabled=false;
            }
        }
    }
}
