from pathlib import Path
p=Path(__file__).parent.parent.parent/'Albuquerque'/'Assets'/'Game'
f=p/'CityBuildings.cs';s=f.read_text('utf-8-sig')
s=s.replace('internal static readonly Vector3 SchoolCentre = new(240f, 0, 290f);\n        const float SchoolLotWidth = 86f;\n        const float SchoolLotDepth = 102f;',"""// Imported front asphalt Y=-.695; its local +35 m end butts the existing road shoulder at Z=314.9.
        internal static readonly Vector3 SchoolCentre = new(240f, .652f, 279.9f);
        Mesh schoolVerge;""")
s=s.replace('Within(point, SchoolCentre, -SchoolLotWidth * .5f, SchoolLotWidth * .5f,\n                -SchoolLotDepth * .5f, SchoolLotDepth * .5f);','SchoolGround.OnLot(point);')
a=s.index('            // A shallow authored apron');b=s.index('\n        }',a)
s=s[:a]+'''            SchoolGround.Register(site.transform);
            schoolVerge=SchoolGround.AddVerge(site.transform,Resources.Load<Material>("Horizon/Arroyo"));'''+s[b:]
s=s.replace('            if (root) Object.Destroy(root);','            SchoolGround.Clear();\n            if (schoolVerge) Object.Destroy(schoolVerge);\n            if (root) Object.Destroy(root);');f.write_text(s,'utf-8')
f=p/'Street.cs';s=f.read_text('utf-8-sig')
s=s.replace('            if(CityBuildings.SchoolLot(p))return -.039f;', '            if(SchoolGround.TryGrade(p,out var schoolGrade))return schoolGrade;')
a=s.index('                        var key=TerrainTile((x+nx)');b=s.index('            // The southern sand slab',a)
s=s[:a]+'''                        SchoolGround.Carve(x,nx,z,nz,VisualCell);
                    }
                }
                SchoolGround.Carve(x0,x1,z0,z1,(a,b,c,d)=>Slab(a,b,c,d,Desert));
            }
            void VisualCell(float x,float nx,float z,float nz)
            {
                var key=TerrainTile((x+nx)*.5f,(z+nz)*.5f);
                if(!chunks.TryGetValue(key,out var chunk))
                {chunk=new DesertChunk();chunks.Add(key,chunk);}
                int i=chunk.verts.Count;
                void Vertex(Vector3 v){chunk.verts.Add(v);chunk.uv.Add(new Vector2(v.x,v.z)*.53f);}
                Vertex(new Vector3(x,Desert,z));Vertex(new Vector3(x,Desert,nz));
                Vertex(new Vector3(nx,Desert,nz));Vertex(new Vector3(nx,Desert,z));
                chunk.indices.Add(i);chunk.indices.Add(i+1);chunk.indices.Add(i+2);
                chunk.indices.Add(i);chunk.indices.Add(i+2);chunk.indices.Add(i+3);
            }
'''+s[b:];f.write_text(s,'utf-8')
