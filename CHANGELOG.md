# 変更履歴

## 0.0.3 - 2026-12-12

### 追加

- AutoLuminous の頂点発光を設定・消去する `model_edit_auto_luminous`、発光する頂点を探す `model_find_auto_luminous`、発光を操作するダミーモーフ9つを足す `model_add_auto_luminous_morphs` を加えた。
- 標準ボーンを持つモデルへ準標準ボーンを足す `model_add_semi_standard_bones` を加えた。
- 剛体と SoftBody の非衝突グループを書く `model_set_pass_groups` を加えた。
- 鏡像の位置に相手を持たない頂点を洗い出す `model_find_unpaired_mirror_vertices` を加えた。
- TransformView に表示するフレームを番号で指定する `motion_set_transform_view_frame` を加えた。
- pmx-editor-mcp の更新とアンインストールの手順を案内する `how_to_update` を加えた。PMXエディタが動いていなくても使え、更新・アンインストールを指示されたエージェントが手順に辿り着ける。
- MCPの Skills 拡張(Skills over MCP)に対応した。対応するクライアントでは、AutoLuminous で光らせる手順のスキル `autoluminous` と、PMX仕様書の場所を案内するスキル `pmx-format-spec` を、別に入れなくても使える。
- `model_edit_weights` に、ボーンチェーンに沿ってウェイトを配る `blendAlongChain` と、隣のチェーンとのあいだでも配る `blendAcrossChains` を加えた。
- `model_edit_weights` の `replaceBone` に、移す割合を決める `ratio`・`ramp` を加え、移した頂点が持つボーンを、ウェイトの重い順に `maxBones` の本数まで絞れるようにした。
- `model_edit_weights` の `fromSurface` に `surfacePmxHandle` を加え、別モデルの面からウェイトを直接写せるようにした。
- `model_edit_faces` に、帯状の面を輪切りにする `loopCut` を加えた。
- `model_create_physics` に、剛体をボーンチェーンに沿う箱へ書き換える `fitBodiesToChains` を加えた。
- `model_copy_from_reference` に、接続剛体の回転を Joint へ写す `jointRotationFromBodyA`・`jointRotationFromBodyB`・`jointRotationBetweenBodies` を加えた。
- `model_insert_elements` に `sourcePmxHandle` を加え、別モデルの頂点・材質・ボーン・モーフ・剛体などを、まとめて写し入れられるようにした。面のように親ごとに並ぶ要素は写せない。写した要素が指すボーンなどは、入れる先の同じ番号のものになる。
- `model_reorder_elements` に `givenOrder` を加え、指した順へ一度に並べ直せるようにした。
- `model_find_vertex_bounds` に `morphs` を加え、モーフを当てた後の位置で測れるようにした。
- 面を、モデル全体の通し番号の区間で指せるようにした。`model_list_faces`・`model_update_faces`・`model_remove_faces`・`model_clone_face`・`model_edit_faces`・`model_insert_elements`・`model_delete_elements`・`model_reorder_elements` には `modelRanges`、`model_edit_materials` には `faceModelRanges`、`view_set_selected_face_indices_pmd_view_connector`・`view_set_selected_face_indices_c_plugin_connector` には `ranges` を加えた。
- `model_add_plane_primitive_builder`・`model_add_box_primitive_builder` などの形を足すツールが、`model_pmx` で作ったPMXにも使えるようにした。

### 変更

- ほかのツールと働きが重なるツール、何も起きないツール、応答から計算できる値を返すだけのツールを削除した。代わりに使うツールは次のとおり。
  - `view_get_selected_vertex_indices_pmd_view_connector`・`view_get_selected_vertex_indices_c_plugin_connector` → `view_get_selected_vertex_indices`
  - `view_get_selected_bone_indices_pmd_view_connector`・`view_get_selected_bone_indices_c_plugin_connector` → `view_get_selected_bone_indices`
  - `view_get_selected_body_indices_pmd_view_connector`・`view_get_selected_body_indices_c_plugin_connector` → `view_get_selected_body_indices`
  - `view_get_selected_joint_indices_pmd_view_connector`・`view_get_selected_joint_indices_c_plugin_connector` → `view_get_selected_joint_indices`
  - `view_get_body_visibles_view_control`・`view_get_body_visibles_body_joint_visibility` → `view_get_body_visibles`
  - `view_get_joint_visibles_view_control`・`view_get_joint_visibles_body_joint_visibility` → `view_get_joint_visibles`
  - `view_set_selected_vertex_indices_pmd_view_connector`・`view_set_selected_vertex_indices_c_plugin_connector` → `view_set_selected_vertex_indices`
  - `view_set_selected_bone_indices_pmd_view_connector`・`view_set_selected_bone_indices_c_plugin_connector` → `view_set_selected_bone_indices`
  - `view_set_selected_body_indices_pmd_view_connector`・`view_set_selected_body_indices_c_plugin_connector` → `view_set_selected_body_indices`
  - `view_set_selected_joint_indices_pmd_view_connector`・`view_set_selected_joint_indices_c_plugin_connector` → `view_set_selected_joint_indices`
  - `view_set_body_visibles_view_control`・`view_set_body_visibles_body_joint_visibility` → `view_set_body_visibles`
  - `view_set_joint_visibles_view_control`・`view_set_joint_visibles_body_joint_visibility` → `view_set_joint_visibles`
  - `view_get_visible_material_indices` → `view_get_checked_material_indices`(絞込のウィンドウを一度も開いていないなど、一覧に項目が無いときは、空でなく `TOOL_NOT_APPLICABLE` を返す)
  - `view_set_camera_parameter` → `view_set_camera_view`(`pos` は `position`、`up` は `upVector` で渡す)
  - `view_update_view_view_control` → `view_update_view_pmd_view_connector`
  - `view_get_view_axis`・`session_get_view_axis` → `view_get_pmd_view_connector` の `cameraPosition`・`cameraTarget`・`cameraUpVector` から計算する
  - `session_get_c_plugin_info_system_connector`・`session_get_c_plugin_info_system_control` → `session_get_c_plugin_info`(後者の `menuText` は、応答の `option.registerMenuText` で読む)
  - `session_run_c_plugin_system_connector`・`session_run_c_plugin_system_control` → `session_run_c_plugin`
  - `session_get_pe_plugin_info` → `session_get_plugin_info`(`menuText` は、応答の `option.registerMenuText` で読む)
  - `session_run_pe_plugin` → `session_run_plugin`
  - `session_find_registered_plugins_from_menu_text` → `session_find_pe_plugins`(`contains` の真偽は逆)
  - `session_get_system_control` → `session_get_system_connector`(`cPluginCount` は `registeredCPluginCount`、`pePluginCount` は `registeredPluginCount` で読む)
  - `session_remove_share_data` → `session_remove_share_object`
  - `session_open_pmd_file` → `session_open_pmx_file`
  - `session_initialize_pmd` → `session_initialize_pmx`
  - `session_import_x_file` → `session_open_x_file`(改名)
  - `session_append_x_file` → `session_append_pmd_file`
  - `session_update_all_lists` → `session_update_list` の `page` に `All` を渡す
  - `model_add_plane_c_primitive_builder` → `model_add_plane_primitive_builder`
  - `model_add_box_c_primitive_builder` → `model_add_box_primitive_builder`
  - `model_add_sphere_c_primitive_builder` → `model_add_sphere_primitive_builder`
  - `model_add_cylinder_c_primitive_builder` → `model_add_cylinder_primitive_builder`
  - `model_add_torus_c_primitive_builder` → `model_add_torus_primitive_builder`
  - `model_add_text_c_primitive_builder` → `model_add_text_primitive_builder`
  - `model_begin_draw`・`model_end_draw`・`model_spray_on`・`model_spray_off` → `model_update_weight_edit_connector` の `drawing`・`spray`
  - `model_clone_vertex_morph_offset`・`model_clone_uv_morph_offset`・`model_clone_bone_morph_offset`・`model_clone_material_morph_offset`・`model_clone_group_morph_offset`・`model_clone_impulse_morph_offset` → `model_clone_morph_offset`
  - `model_clone_bone_node_item`・`model_clone_morph_node_item` → `model_clone_node_item`
  - `model_clone_header` → `model_list_headers`・`model_update_headers`
  - `model_clone_model_info` → `model_list_model_infos`・`model_update_model_infos`
  - `motion_clone_vmd_bone_key`・`motion_clone_vmd_camera_key`・`motion_clone_vmd_light_key`・`motion_clone_vmd_morph_key`・`motion_clone_vmd_self_shadow_key` → `motion_clone_vmd_frame_key`
  - `motion_clone_vme_bone_state`・`motion_clone_vme_camera_state`・`motion_clone_vme_light_state`・`motion_clone_vme_single_value_state` → `motion_clone_vme_event_state`(カメラ状態の写しは、位置へ書くと写す元の位置も変わる)
  - `motion_clone_vme_scale` → `motion_clone_vme_vector_value`
  - `motion_clone_vme_position`・`motion_clone_vme_direction` → 代わりは無い(写しへ書くと写す元も変わるもの)
  - `motion_compare_to_vmd_bone_key`・`motion_compare_to_vmd_camera_key`・`motion_compare_to_vmd_frame_key`・`motion_compare_to_vmd_light_key`・`motion_compare_to_vmd_morph_key`・`motion_compare_to_vmd_self_shadow_key`・`motion_compare_to_vmd_visible_ik_key` → `motion_list_vmd_frame_keys` の `frameIndex` の差から計算する
  - `motion_add_element_vme_group`・`motion_add_bone_vme_group_bone`・`motion_add_morph_vme_group_morph` → `motion_add_elements_vme_group`(`el` の代わりに `elArr` へ配列で渡す)
  - `motion_get_bone_vme_group_bone`・`motion_get_morph_vme_group_morph` → `motion_get_element_vme_group`(`boneIndex` は `index` で渡す)
  - `motion_get_group_bones_vme_group_bone`・`motion_get_group_morphs_vme_group_morph` → `motion_get_group_elements_vme_group`
  - `motion_bone_vme_result` → `motion_get_bone_result_vme_result`
  - `motion_morph_vme_result` → `motion_get_morph_result_vme_result`
  - `motion_camera_vme_result` → `motion_get_camera_result_vme_result`
  - `motion_light_vme_result` → `motion_get_light_result_vme_result`
  - `motion_p_vme_bone` → `motion_position_vme_bone`
  - `motion_t_vme_bone` → `motion_translate_vme_bone`
  - `motion_r_vme_bone` → `motion_rotate_vme_bone`
  - `motion_s_vme_bone` → `motion_scale_vme_bone`
  - `motion_d_vme_bone` → `motion_direction_vme_bone`
  - `motion_p_vme_bone_state` → `motion_position_vme_bone_state`
  - `motion_t_vme_bone_state` → `motion_translation_vme_bone_state`
  - `motion_r_vme_bone_state` → `motion_rotation_vme_bone_state`
  - `motion_s_vme_bone_state` → `motion_scale_vme_bone_state`
  - `motion_d_vme_bone_state` → `motion_direction_vme_bone_state`
  - `motion_p_vme_camera_position` → `motion_position_vme_camera_position`
  - `motion_t_vme_camera_position` → `motion_translate_vme_camera_position`
  - `motion_p_vme_camera_state` → `motion_position_vme_camera_state`
  - `motion_t_vme_camera_state` → `motion_translation_vme_camera_state`
  - `motion_pos_vme_camera` → `motion_position_vme_camera`
  - `motion_tgt_vme_camera` → `motion_target_vme_camera`
  - `motion_c_vme_light` → `motion_color_vme_light`
  - `motion_d_vme_light` → `motion_direction_vme_light`
  - `motion_c_vme_light_state` → `motion_color_vme_light_state`
  - `motion_d_vme_light_state` → `motion_direction_vme_light_state`
  - `motion_v_vme_single_value_element` → `motion_value_vme_single_value_element`
  - `motion_v_vme_single_value_state` → `motion_value_vme_single_value_state`
  - `motion_to_bone_state_vme_bone`・`motion_to_bs_vme_bone`・`motion_to_camera_state_vme_camera_position`・`motion_to_cs_vme_camera_position`・`motion_to_light_state_vme_light`・`motion_to_ls_vme_light`・`motion_to_value_state_vme_single_value_element`・`motion_to_vs_vme_single_value_element` → 使わずに、元のハンドルをそのまま渡す
  - `motion_get_vme_position_operator`・`motion_get_ip_vme_position_operator` → `motion_list_vme_positions` の `position`・`initialPosition`
  - `motion_get_vme_direction_operator` → `motion_list_vme_directions` の `direction`
  - `motion_get_gs_vme_scaling_operator` → `motion_list_vme_scales` の `globalScale`
  - `motion_get_a_vme_single_value_operator`・`motion_get_v_vme_single_value_operator` → `motion_list_vme_single_values` の `acceleration`・`velocity`
  - `motion_get_a_vme_quaternion_value_operator`・`motion_get_v_vme_quaternion_value_operator` → `motion_list_vme_quaternion_values` の `acceleration`・`velocity`
  - `motion_get_a_vme_vector_value_operator`・`motion_get_v_vme_vector_value_operator` → `motion_list_vme_vector_values` の `acceleration`・`velocity`
  - `motion_clear_vmd_bone_pose_state` → `motion_from_pose_array_vmd_bone_pose_state` に空の並びを渡す
  - `motion_clear_vme_path` → `motion_set_point_vme_path` に空の並びを渡す
  - `motion_clear_vme_direction_operator` → `motion_set_vme_direction_operator` に単位元を渡し、`op` は `Set` にする
  - `motion_clear_a_vme_single_value_operator` → `motion_set_a_vme_single_value_operator` に0(回転は単位元)を渡し、`op` は `Set` にする
  - `motion_clear_v_vme_single_value_operator` → `motion_set_v_vme_single_value_operator` に0(回転は単位元)を渡し、`op` は `Set` にする
  - `motion_set_zero_vme_single_value_event_operator`・`motion_set_zero_a_vme_single_value_event_operator`・`motion_set_zero_v_vme_single_value_event_operator` → `motion_set_vme_single_value_event_operator`・`motion_set_a_vme_single_value_event_operator`・`motion_set_v_vme_single_value_event_operator` に0(回転は単位元)を渡し、`op` は `Set` にする
  - `motion_clear_a_vme_quaternion_value_operator` → `motion_set_a_vme_quaternion_value_operator` に0(回転は単位元)を渡し、`op` は `Set` にする
  - `motion_clear_v_vme_quaternion_value_operator` → `motion_set_v_vme_quaternion_value_operator` に0(回転は単位元)を渡し、`op` は `Set` にする
  - `motion_set_zero_vme_quaternion_value_event_operator`・`motion_set_zero_a_vme_quaternion_value_event_operator`・`motion_set_zero_v_vme_quaternion_value_event_operator` → `motion_set_vme_quaternion_value_event_operator`・`motion_set_a_vme_quaternion_value_event_operator`・`motion_set_v_vme_quaternion_value_event_operator` に0(回転は単位元)を渡し、`op` は `Set` にする
  - `motion_clear_a_vme_vector_value_operator` → `motion_set_a_vme_vector_value_operator` に0(回転は単位元)を渡し、`op` は `Set` にする
  - `motion_clear_v_vme_vector_value_operator` → `motion_set_v_vme_vector_value_operator` に0(回転は単位元)を渡し、`op` は `Set` にする
  - `motion_set_zero_vme_vector_value_event_operator`・`motion_set_zero_a_vme_vector_value_event_operator`・`motion_set_zero_v_vme_vector_value_event_operator` → `motion_set_vme_vector_value_event_operator`・`motion_set_a_vme_vector_value_event_operator`・`motion_set_v_vme_vector_value_event_operator` に0(回転は単位元)を渡し、`op` は `Set` にする
  - `motion_rotate_bone_about_axis` → 回転の角度を計算し、`motion_update_transform_view_connector` の `boneRotateXyz` へ書いてから `motion_bone_rotate` で回す(書いた角度は残るので、要るなら元の値へ書き戻す)
  - `motion_create_front_directions_vme_path` → 方向を計算して `motion_register_direction_event_vme_path` へ渡す
  - `session_save_material_name`・`motion_set_vmd_vme` → 代わりは無い(呼んでも何も起きないもの)
- `session_open_pmx_file` と `session_open_x_file` に、編集中のモデルを置き換える確認の `confirm` が要るようになった。渡さないと実行しない。
- `model_edit_weights` の `replaceBone` の `fromBone`・`toBone` を、整数1つでなく配列で受け、複数組を一度に付け替えるようにした。
- `model_edit_weights` の `fromMirror` が、左右でわずかにずれた頂点へも写し、相手を持たない頂点の数を `unpaired` で返すようにした。
- `model_edit_vertices` の `copyFromBase` が、頂点や面の数が違う手本からも写せるようにした。SDEF の値は、手本と同じ名前の2本のボーンで変形する頂点にだけ写し、ほかの頂点では写した位置に合わせて C を置き直す。
- `model_list_*` などの `fields` で、その指し方では返らない `handle`・`index` などの識別項目を選ぶと、読み飛ばさずに拒否し、返る指し方を示すようにした。
- `model_list_node_items` の `fields` から、選んでも値が返らない `boneItem`・`isBone`・`isMorph`・`morphItem` を外した。
- `session_close` が、やり直せる操作が残っているときも閉じるのを拒否するようにした。
- `model_edit_weights` の `replaceBone` が、`suppressUndo` を渡したときは移した頂点だけを書き換えるようにした。ほかの頂点のウェイトは正規化されない。
- `model_edit_weights` の `replaceBone` が、移す頂点が1つも無いときはモデルを書き換えず、元に戻す操作も増やさないようにした。
- 対象を区間で指す `range`・`ranges` の組に `start`・`count` 以外の項目があると、無視せずに拒否するようにした。
- 一度に渡せる件数の上限を、`model_create_physics` の `indices`・`ranges`、`model_edit_faces` の `indices`・`ranges`・`parentIndices`・`modelIndices`、`model_edit_weights` の `indices`・`ranges`・`targetIndices`・`excludeBones`・`materialIndices`・`surfaceMaterialIndices`、`model_find_vertex_bounds` の `indices`・`ranges`・`materialIndices`・`boxes` で引き下げた。
- `editor_press_saving_item` が、末尾のピリオドを除くと拡張子が残らないなど、拡張子の付いたファイルにならない保存先を、押す前に拒否するようにした。
- `find_tool` で、足すものや写しを作るツールを「材質モーフ」のような日本語の種類名で、`model_validate_pmx` を「未使用」「孤立」などの語で引けるようにした。
- `model_add_bones` などモデルへ要素を足すツールと `motion_add_vmd_*_keys` の説明に、渡すハンドルを返すツールの名前を加えた。
- `model_clone_*`・`motion_clone_*` の説明に、返るハンドルの並び順と手放し方を加えた。
- ボーンや頂点などを位置で参照する要素を作る・写す・書き換える・足すツール(`model_bone_morph_offset`・`model_clone_*`・`model_update_*`・`model_add_*` など)の説明に、その位置がどのモデルのどの時点の並びで決まるかを加えた。
- `model_insert_elements`・`model_edit_vertices`・`model_edit_materials` の説明に、複製した要素が元の位置の昇順に並ぶことを加えた。
- `view_capture_image`・`view_get_client_image_pmd_view_connector`・`view_get_client_image_sub_view_connector` の説明に、TransformView で付けただけの姿勢は写らないことと、`motion_get_client_image` で撮ることを、`motion_get_client_image` の説明に、ボーンの線とハンドルを消す方法を加えた。
- `motion_bone_rotate`・`motion_bone_translate`・`motion_bone_scaling` の説明に、TransformView の一覧でボーンが選ばれていないときと、Shift・Ctrl・Alt を押している間は拒否することを加えた。
- `view_get_parts_select_connector`・`view_update_parts_select_connector` の説明に、絞込のウィンドウを一度も開かないまま材質で絞り込むと、どの材質も描かれなくなることを加えた。
- `model_validate_pmx` の説明に、結果の各キーに当たるエディタの表示名を加えた。
- `session_find_pe_plugins`・`session_find_c_plugins` の説明に、`contains` の真偽による探し方の違いを加えた。
- `session_open_pmx_file` と `session_append_pmd_file` の説明に、受け付けるファイルの種類を加えた。
- `motion_register_position_event_vme_path`・`motion_register_direction_event_vme_path` の説明に、値を1フレームに1つずつ登録することを加えた。
- インストール指示書を、登録先の指定が無ければ導入するエージェント自身のクライアントへ登録し、更新では公式の GitHub Release から最新版を取得して照合する手順に改めた。Claude Code CLI へ登録するときは、2.1.331 以上を推奨する。

### 修正

- 実行ファイルの名前が `PmxEditor.exe` の64ビット版 PMXエディタ(0.2.7.5 など)へ、インストール指示書の手順では導入できなかった不具合を直した。
- 実行ファイルの名前が `PmxEditor.exe` の64ビット版 PMXエディタが、起動していても pmx-editor-mcp の接続を待ち受けていないと、`list_editors` に現れなかった不具合を直した。
- `session_close` で閉じると、成功しても接続が切れたという誤りが返っていた不具合を直した。終了を受け付けたら先に成功を返す。閉じたかどうかは `list_editors` で確かめる。
- `model_edit_bones` の `addRootParent` で足した「全ての親」ボーンが回転しかできず、モデル全体を移動できなかった不具合を直した。
- `model_edit_weights` の `replaceBone` で、SDEF の頂点の3本目以降のボーンのウェイトが `toBone` へ移らなかった不具合を直した。
- `model_add_morph_offsets` で種類の合わないオフセットを足すか、`model_update_morphs` でオフセットに合わない `kind` へ変えると、反映のときにエディタの中で失敗していた不具合を直した。呼び出しを拒否し、使うべきツールを示す。
- `pmxHandle` で指したモデルへ `model_update_*` で位置・回転・色などの成分を持つ値に null を渡すと失敗し、先に書いた分だけがモデルに残っていた不具合を直した。書く前に拒否する。
- `model_edit_faces` の `swapDiagonal` が、同じ頂点を2度使う面を組にして失敗することがあった不具合を直した。そうした面は飛ばす。
- `model_remove_faces`・`model_remove_morph_offsets`・`model_remove_node_items`・`model_remove_soft_body_anchors` に `parentHandles` を渡して親から子を外した後、その親を `model_add_materials`・`model_add_morphs`・`model_add_nodes`・`model_add_soft_bodies` で足すと、外した子の参照が残って範囲外と拒否されていた不具合を直した。
- `editor_press_saving_item` の保存先を `/` で区切ったパスで渡すと、保存に失敗していた不具合を直した。
- `editor_press_saving_item` で、ファイルに保存していないモデルの姿勢を TransformView の VPD 保存から書き出そうとすると、原因を示さずに失敗していた不具合を直した。先にモデルを保存するか開くよう案内する。
- エディタがダイアログを表示している間にツールを呼ぶと返る `TOOL_PROMPT_SHOWN` に、ダイアログのタイトルや本文が載らないことがあった不具合を直した。

## 0.0.2 - 2026-11-14

### 追加

- 要素を指す引数に `start`・`count` の組の並び `ranges` を加え、ツールが返す `runs`・`vertexRuns` を渡して複数の範囲を1回の呼び出しで指せるようにした。

### 修正

- `fields` に、その対象の指し方では返さない `handle`・`index` などの識別項目を名指ししても拒否せず、読み飛ばすよう直した。

## 0.0.1 - 2026-10-17

初回リリース。
