using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace BoxBoxBox
{
    // A render-only stage outside the garage. Never changes a gameplay camera,
    // layer mask, collider, global render setting, listener or physics object.
    internal sealed class CircuitView : IDisposable
    {
        const int Layer=27;
        readonly CircuitMap map=new();
        readonly List<Mesh> meshes=new();
        readonly GameObject[] rivals=new GameObject[3];
        readonly GameObject root;
        readonly RawImage panel;
        readonly Camera eye;
        readonly RenderTexture target;
        readonly Material material;
        readonly GameObject pit,water;
        readonly CircuitFrames frames=new();
        bool? weather;
        bool disposed;

        internal CircuitView(RectTransform rect)
        {
            try
            {
                if(!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset) ||
                    !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32))
                    throw new NotSupportedException("URP camera target unavailable");
                var shader=Resources.Load<Shader>("BBB_Circuit");
                if(!shader || !shader.isSupported || shader.passCount==0)
                    throw new NotSupportedException("Circuit shader unavailable");
                material=new Material(shader);
                root=new GameObject("Circuit • presentation");
                root.SetActive(false);
                root.transform.position=new Vector3(4096,-512,4096);
                var geometry=new CircuitGeometry(map);
                for(int from=CircuitMap.Start;from<CircuitMap.End;from+=128)
                {
                    geometry.Road(from,Math.Min(from+128,CircuitMap.End));
                    Part("Road "+from,geometry);
                }
                geometry.Pit();
                pit=Part("Box",geometry);
                geometry.Water();
                water=Part("Wet patches",geometry);
                for(int i=0;i<3;i++)
                {
                    geometry.Car(i==0?0xe8453e:i==1?0xffb426:0x58d1e8);
                    rivals[i]=Part("Rival "+i,geometry);
                }

                target=new RenderTexture(960,540,24,RenderTextureFormat.ARGB32) {
                    name="Circuit view", antiAliasing=1, useMipMap=false, autoGenerateMips=false
                };
                if(!target.Create()) throw new InvalidOperationException("No circuit target");
                var cam=new GameObject("Cockpit sightline");
                cam.transform.SetParent(root.transform,false);
                eye=cam.AddComponent<Camera>();
                eye.targetTexture=target;
                eye.cullingMask=1<<Layer;
                eye.clearFlags=CameraClearFlags.SolidColor;
                eye.nearClipPlane=.25f; eye.farClipPlane=CircuitMap.View;
                eye.aspect=16f/9; eye.fieldOfView=2*Mathf.Atan(360f/660)*Mathf.Rad2Deg;
                eye.allowHDR=false; eye.allowMSAA=false;
                var extra=eye.GetUniversalAdditionalCameraData();
                extra.renderPostProcessing=false;
                extra.renderShadows=false;
                extra.requiresColorOption=CameraOverrideOption.Off;
                extra.requiresDepthOption=CameraOverrideOption.Off;
                var image=new GameObject("Circuit colour",typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage));
                image.transform.SetParent(rect,false);
                image.transform.SetAsFirstSibling();
                panel=image.GetComponent<RawImage>();
                panel.enabled=false;
                panel.texture=target;
                panel.raycastTarget=false;
                panel.rectTransform.sizeDelta=rect.sizeDelta;
                RenderPipelineManager.endCameraRendering+=Rendered;
            }
            catch { Dispose(); throw; }
        }

        GameObject Part(string name,CircuitGeometry geometry)
        {
            int count=geometry.Faces.Count;
            var positions=new Vector3[count*4];
            var colors=new Color32[count*4];
            var indices=new int[count*6];
            static Vector3 World(CircuitMap.Point p) => new Vector3(p.X,p.Y,p.Z);
            for(int i=0;i<count;i++)
            {
                var face=geometry.Faces[i];
                int v=i*4,t=i*6,c=face.RGB;
                positions[v]=World(face.A); positions[v+1]=World(face.B);
                positions[v+2]=World(face.C); positions[v+3]=World(face.D);
                var color=new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
                colors[v]=colors[v+1]=colors[v+2]=colors[v+3]=color;
                indices[t]=v; indices[t+1]=v+1; indices[t+2]=v+2;
                indices[t+3]=v; indices[t+4]=v+2; indices[t+5]=v+3;
            }
            var mesh=new Mesh { name=name };
            meshes.Add(mesh);
            mesh.vertices=positions;
            mesh.colors32=colors;
            mesh.triangles=indices;
            mesh.UploadMeshData(true);
            var part=new GameObject(name) { layer=Layer };
            part.transform.SetParent(root.transform,false);
            part.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            return part;
        }

        void Rendered(ScriptableRenderContext context,Camera camera)
        {
            if(camera==eye) frames.Rendered(Time.frameCount);
        }

        internal bool Present(float progress,float side,float steering,float pitch,bool wet,bool serviced,
            float[] bots,float[] lanes,float[] waits,float finish)
        {
            if(!target.IsCreated() || !eye || !panel || !material.shader.isSupported)
                throw new InvalidOperationException("Circuit camera lost");
            if(weather!=wet)
            {
                weather=wet;
                Color sky=wet?new Color32(128,149,168,255):new Color32(134,213,237,255);
                eye.backgroundColor=sky;
                material.SetColor("_Sky",sky);
                material.SetColor("_Tint",wet?new Color(.76f,.85f,.94f):Color.white);
                water.SetActive(wet);
            }
            if(pit.activeSelf==serviced) pit.SetActive(!serviced);
            var pose=map.Sample(CircuitMap.Wrap(progress));
            var head=pose.At(side,1.24f);
            eye.transform.SetLocalPositionAndRotation(new Vector3(head.X,head.Y,head.Z),
                Quaternion.Euler(6.91f+pitch,pose.Yaw*Mathf.Rad2Deg-steering*1.3f,0));
            for(int i=0;i<rivals.Length;i++)
            {
                bool visible=map.Rival(progress,bots[i],bots[i]<finish && waits[i]<=0,out var rival);
                var car=rivals[i];
                if(car.activeSelf!=visible) car.SetActive(visible);
                if(!visible) continue;
                var center=rival.At(lanes[i]);
                car.transform.SetLocalPositionAndRotation(new Vector3(center.X,center.Y,center.Z),
                    Quaternion.Euler(0,rival.Yaw*Mathf.Rad2Deg,0));
            }
            if(!root.activeSelf)
            {
                frames.Start(Time.frameCount);
                root.SetActive(true);
            }
            // Retain the original road until the pipeline has produced a frame.
            if(frames.Lost(Time.frameCount))
                throw new InvalidOperationException("No circuit camera frames");
            panel.enabled=frames.Visible;
            return panel.enabled;
        }

        internal void Suspend()
        {
            if(!frames.Active) return;
            frames.Suspend();
            if(root && root.activeSelf) root.SetActive(false);
            if(panel) panel.enabled=false;
        }

        public void Dispose()
        {
            if(disposed) return;
            disposed=true;
            RenderPipelineManager.endCameraRendering-=Rendered;
            Suspend();
            if(eye) eye.targetTexture=null;
            if(panel) Object.Destroy(panel.gameObject);
            if(root) Object.Destroy(root);
            if(target) { target.Release(); Object.Destroy(target); }
            if(material) Object.Destroy(material);
            foreach(var mesh in meshes) Object.Destroy(mesh);
        }
    }
}
