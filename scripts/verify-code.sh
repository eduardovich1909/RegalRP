#!/usr/bin/env bash
set -Eeuo pipefail
cd "$(dirname "$0")/.."
python3 tests/check_sim_auto_install_contract.py
python3 tests/check_sim_paid_change_contract.py
node tests/regal-sim-change-native.mjs
python3 tests/check_audit_regressions.py
python3 tests/check_gang_capture_teleport_contract.py
python3 tests/check_festive_collection_contract.py
python3 tests/check_driving_exam_contract.py
python3 tests/check_progression_contract.py
python3 tests/check_passive_progress_contract.py
python3 tests/check_daily_online_reward_contract.py
python3 tests/check_house_sale_contract.py
python3 tests/check_state_house_purchase_contract.py
node tests/regal-state-house-client.mjs
python3 tests/check_survival_contract.py
python3 tests/check_item_catalog_contract.py
python3 tests/check_treasury_contract.py
python3 tests/check_faction_stock_money_contract.py
python3 tests/check_organization_cash_contract.py
python3 tests/check_organization_resource_contract.py
python3 tests/check_organization_creation_contract.py
node tests/regal-org-create-client.mjs
python3 tests/check_organization_dissolution_contract.py
node tests/regal-org-dissolve-client.mjs
python3 tests/check_organization_fleet_contract.py
python3 tests/check_personal_showroom_contract.py
python3 tests/check_personal_dealer_contract.py
python3 tests/check_state_business_purchase_contract.py
python3 tests/check_organization_upgrade_contract.py
python3 tests/check_organization_option_contract.py
python3 tests/check_organization_leader_contract.py
python3 tests/check_vehicle_tuning_contract.py
node tests/regal-vehicle-tuning-client.mjs
python3 tests/check_lscustom_ui_contract.py
node tests/regal-lscustom-ui.mjs
python3 tests/check_house_upgrade_contract.py
node tests/regal-home-upgrade-client.mjs
python3 tests/check_garage_upgrade_contract.py
node tests/regal-garage-upgrade-client.mjs
python3 tests/check_furniture_trade_contract.py
node tests/regal-furniture-trade-client.mjs
python3 tests/check_furniture_craft_contract.py
python3 tests/check_org_evac_contract.py
python3 tests/check_house_resident_contract.py
python3 tests/check_impound_contract.py
python3 tests/check_carwash_contract.py
python3 tests/check_clothes_purchase_contract.py
python3 tests/check_appearance_purchase_contract.py
node tests/regal-appearance-purchase-client.mjs
node tests/regal-pet-purchase-client.mjs
node tests/regal-virtual-catalog-client.mjs
node tests/regal-clothes-purchase-client.mjs
python3 tests/check_regal_fitting_contract.py
node tests/regal-fitting-client.mjs
node --test tests/regal-clothes-preview-composition.mjs
node tests/regal-vehicle-dirt-client.mjs
node tests/regal-impound-client.mjs
node tests/regal-resident-client.mjs
python3 tests/check_house_invite_contract.py
node tests/regal-house-invite-client.mjs
node tests/regal-org-evac-client.mjs
node tests/regal-org-upgrade-client.mjs
node --test tests/regal-org-table-bridge.mjs tests/regal-tablet-family.mjs tests/regal-cef-group-lifecycle.mjs tests/regal-org-rank-popup.mjs
node tests/regal-org-fleet-client.mjs
node tests/regal-showroom-display.mjs
node tests/regal-showroom-client.mjs
python3 tests/check_fraction_resource_contract.py
python3 tests/check_faction_resource_transfer_contract.py
python3 tests/check_faction_cargo_contract.py
python3 tests/check_ground_drop_contract.py
python3 tests/check_backpack_ground_contract.py
python3 tests/check_virtual_bag_contract.py
python3 tests/check_black_market_retirement.py
node tests/regal-virtual-bag-client.mjs
node tests/regal-market-client.mjs
node tests/regal-market-display.mjs
python3 tests/check_public_safe_contract.py
node tests/regal-public-safe-client.mjs
python3 tests/check_public_safe_loot_contract.py
node tests/regal-faction-cargo-client.mjs
node tests/regal-faction-stock-money-client.mjs
python3 tests/check_paid_license_contract.py
python3 tests/check_fuel_depot_contract.py
python3 tests/check_mechanic_service_contract.py
python3 tests/check_ticket_payment_contract.py
python3 tests/check_medkit_sale_contract.py
python3 tests/check_ems_heal_contract.py
python3 tests/check_safe_zone_contract.py
python3 tests/check_station_fuel_contract.py
python3 tests/check_government_fuel_contract.py
python3 tests/check_gascan_contract.py
python3 tests/check_vehicle_repair_contract.py
python3 tests/check_vehicle_evac_contract.py
python3 tests/check_auto_plus_contract.py
dotnet run --project tests/Regal.AutoPlus.Tests/Regal.AutoPlus.Tests.csproj
node tests/regal-auto-plus-client.mjs
node tests/regal-auto-plus-prewarm.mjs
python3 tests/check_public_parking_contract.py
python3 tests/check_stored_parking_contract.py
node tests/regal-public-parking-client.mjs
node tests/regal-public-parking-world.mjs
node tests/regal-car-hud-telemetry.mjs
node tests/audit-vehicle-handling.cjs
node --test tests/vehicle-handling.test.mjs tests/vehicle-handling-measurement.test.mjs
node tests/regal-client-perf.mjs
node tests/regal-hud-v30-vehicle.mjs
python3 tests/check_regal_hud_v30_contract.py
python3 tests/check_regal_passport_contract.py
python3 tests/check_regal_blip_cleanup_contract.py
python3 tests/check_f2_transparency_contract.py
python3 tests/check_hud_layout_contract.py
python3 tests/check_hud_notice_contract.py
python3 tests/check_regal_admin_ui_contract.py
node tests/regal-admin-native.mjs
python3 tests/check_online_reward_notice_contract.py
node tests/regal-hud-chat-layout.mjs
dotnet run --project tests/Regal.ChatLayout.Tests/Regal.ChatLayout.Tests.csproj
python3 tests/check_vehicle_mileage_contract.py
python3 tests/check_regal_performance_contract.py
python3 tests/check_atm_layout_contract.py
python3 tests/check_atm_cash_contract.py
python3 tests/check_atm_cash_feedback.py
node tests/regal-atm-cash-native.mjs
dotnet run --project tests/Regal.AtmCashEntry.Tests/Regal.AtmCashEntry.Tests.csproj
python3 tests/check_atm_house_tax_contract.py
python3 tests/check_atm_business_tax_contract.py
python3 tests/check_atm_transfer_contract.py
python3 tests/check_vehicle_idle_contract.py
node tests/regal-inventory-route.mjs
node tests/regal-clothing-equip-slots.mjs
python3 tests/check_clothes_native_projection.py
python3 tests/check_clothing_inventory_purchase.py
node tests/regal-entry-glass.mjs
node tests/figma-onboarding-contract.mjs
node tests/regal-auth-scene-client.mjs
node tests/regal-auth-startup-bridge.mjs
dotnet run --project tests/Regal.VehicleMileage.Tests/Regal.VehicleMileage.Tests.csproj
dotnet run --project tests/Regal.ServerPerformance.Tests/Regal.ServerPerformance.Tests.csproj
python3 tests/check_rental_request_contract.py
node --test tests/regal-rental-quote-client.mjs
python3 tests/check_phone_gps_contract.py
node tests/regal-phone-gps.mjs
python3 tests/check_phone_notification_contract.py
node tests/regal-phone-notifications.mjs
node --test tests/regal-camera-close.mjs
python3 tests/check_mayor_treasury_contract.py
node scripts/generate-safe-zones.mjs
node --test tests/regal-safe-zone-client.mjs tests/regal-station-fuel-client.mjs tests/regal-station-fuel-display.mjs
node tests/ems-heal-zone-reference.mjs
node tests/client-regressions.mjs
node tests/regal-store-offer.mjs
node tests/regal-case-cover-art.mjs
node tests/regal-case-reward-art.mjs
node tests/regal-vehicle-identity.mjs
node scripts/generate-vehicle-identity.cjs --check
node tests/regal-job-selector.mjs
node tests/regal-active-reward-pin.mjs
node tests/regal-online-reward-native.mjs
node tests/regal-f2-store-native.mjs
node tests/regal-rb-history-native.mjs
python3 tests/check_rb_gift_retirement_contract.py
node tests/regal-rb-gift-retirement-native.mjs
python3 tests/check_f2_store_contract.py
node tests/regal-store-polish.mjs
node tests/regal-currency-presentation.mjs
python3 tests/check_regal_brand_presentation.py
python3 tests/check_f2_reports_contract.py
node tests/regal-f2-reports-native.mjs
node tests/regal-admin-report-integration.mjs
node tests/regal-f2-admin-sim-integration.mjs
dotnet run --project tests/Regal.ReportRules.Tests/Regal.ReportRules.Tests.csproj
node --test tests/regal-navigation.mjs tests/regal-progression.mjs tests/regal-passive-progress.mjs tests/regal-survival.mjs
node --test tests/regal-f3-prefetch.mjs
node tests/regal-character-statistics.mjs
node tests/regal-character-summary.mjs
node --test tests/regal-phone-recents.mjs tests/regal-phone-display.mjs
node tests/regal-phone-wallpaper-session.mjs
python3 tests/check_gallery_scope_contract.py
python3 tests/check_tablet_property_contract.py
node --test tests/regal-tablet-property.mjs tests/regal-property-catalog.mjs tests/regal-phone-bank.mjs tests/regal-phone-gallery.mjs tests/regal-gallery-capture.mjs
node tests/regal-home-management.mjs
python3 tests/check_phone_bank_transfer_contract.py
dotnet run --project tests/Regal.Gallery.Tests/Regal.Gallery.Tests.csproj
node --test tests/regal-club-menu.mjs
dotnet run --project tests/Regal.ClubMenu.Tests/Regal.ClubMenu.Tests.csproj
node --test tests/regal-weather-forecast.mjs
dotnet run --project tests/Regal.WeatherForecast.Tests/Regal.WeatherForecast.Tests.csproj
node tests/regal-daily-reward-calendar.mjs
dotnet run --project tests/Regal.DailyRewardCalendar.Tests/Regal.DailyRewardCalendar.Tests.csproj
node --test tests/regal-starter-route.mjs
node --test tests/regal-realtor-payment.mjs
python3 tests/check_tent_offer_contract.py
python3 tests/check_f2_subpages_contract.py
python3 tests/check_f2_sidebar_contract.py
python3 tests/check_f2_battlepass_contract.py
python3 tests/check_battlepass_mission_refresh_contract.py
python3 tests/check_battlepass_purchase_contract.py
python3 tests/check_battlepass_claim_contract.py
python3 tests/check_finance_payout_contract.py
python3 tests/check_finance_shop_contract.py
python3 tests/check_finance_fuel_contract.py
python3 tests/check_finance_ticket_contract.py
python3 tests/check_finance_payday_contract.py
python3 tests/check_finance_mechanic_contract.py
python3 tests/check_finance_ems_contract.py
python3 tests/check_finance_medkit_contract.py
python3 tests/check_finance_showroom_contract.py
python3 tests/check_finance_state_business_contract.py
python3 tests/check_finance_state_house_contract.py
python3 tests/check_finance_private_house_contract.py
python3 tests/check_finance_private_vehicle_contract.py
node tests/regal-f2-battlepass-client.mjs
node tests/regal-f2-battlepass-view.mjs
dotnet run --project tests/Regal.BattlePassSnapshot.Tests/Regal.BattlePassSnapshot.Tests.csproj
python3 tests/check_regal_catalog_death_contract.py
node tests/regal-tent-offer-client.mjs
dotnet run --project tests/Regal.TentOffer.Tests/Regal.TentOffer.Tests.csproj
python3 tests/check_family_invite_scope.py
node tests/regal-family-invite-client.mjs
dotnet run --project tests/Regal.Security.Tests/Regal.Security.Tests.csproj
dotnet run --project tests/Regal.Profile.Tests/Regal.Profile.Tests.csproj
dotnet run --project tests/Regal.DrivingExam.Tests/Regal.DrivingExam.Tests.csproj
dotnet run --project tests/Regal.Progression.Tests/Regal.Progression.Tests.csproj
python3 tests/check_starter_action_contract.py
dotnet run --project tests/Regal.StarterQuestRoute.Tests/Regal.StarterQuestRoute.Tests.csproj
python3 tests/check_quest_conversation_contract.py
dotnet run --project tests/Regal.QuestConversation.Tests/Regal.QuestConversation.Tests.csproj
node --test tests/regal-quest-selection.mjs
node --test tests/regal-quest-hud.mjs
node --test tests/regal-starter-intro.mjs
python3 tests/check_quest_hud_contract.py
dotnet run --project tests/Regal.QuestSelection.Tests/Regal.QuestSelection.Tests.csproj
dotnet run --project tests/Regal.PassiveProgress.Tests/Regal.PassiveProgress.Tests.csproj
dotnet run --project tests/Regal.DailyOnlineReward.Tests/Regal.DailyOnlineReward.Tests.csproj
dotnet run --project tests/Regal.Survival.Tests/Regal.Survival.Tests.csproj
dotnet run --project tests/Regal.SafeZones.Tests/Regal.SafeZones.Tests.csproj
python3 tests/check_admin_panel_contract.py
dotnet run --project tests/Regal.AdminPanel.Tests/Regal.AdminPanel.Tests.csproj
dotnet build dotnet/resources/NeptuneEvo/NeptuneEvo.csproj
node scripts/build-client.cjs
node tests/regal-vehicle-art.mjs
node tests/regal-fluid.cjs
node tests/regal-typography.cjs
node tests/regal-typography-bundle.cjs
node tests/regal-typescript-migration.cjs
node tests/project-assets.mjs
